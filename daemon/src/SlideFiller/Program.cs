/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller
 * File: Program.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Globalization;
using System.Reflection;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Serilog.Events;
using Serilog.Exceptions;
using SlideFiller.Infrastructure.Logging.Adapters;
using SlideFiller.Infrastructure.Storage.Services;
using SlideFiller.Protocol;
using SlideFiller.Server;
using Velopack;
using Registration = SlideFiller.Infrastructure.Workflows.Registration;

namespace SlideFiller;

/// <summary>
///     Application entry point: the headless daemon. Bootstraps the single-instance guard, system logging and DB
///     migration, then serves clients on the pipe until it is told to stop or has been idle for a while.
/// </summary>
internal static partial class Program
{
	/// <summary>How long the daemon waits with no client and no running workflow before it stops.</summary>
	public static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(5);

	/// <summary>The ASCII art the system log opens with.</summary>
	private const string Banner = """
   _____ _ _     _      ______ _ _ _
  / ____| (_)   | |    |  ____(_) | |
 | (___ | |_  __| | ___| |__   _| | |_ ___ _ __
  \___ \| | |/ _` |/ _ \  __| | | | __/ _ \ '__|
  ____) | | | (_| |  __/ |    | | | ||  __/ |
 |_____/|_|_|\__,_|\___|_|    |_|_|\__\___|_|
""";

	[GeneratedRegex("^[A-Za-z0-9_-]+$")]
	private static partial Regex PipeNameFormat();

	/// <summary>Application entry point.</summary>
	/// <param name="args">Command-line arguments; <c>serve</c> (the default) runs the daemon.</param>
	/// <returns>The process exit code.</returns>
	public static async Task<int> Main(string[] args)
	{
		// Must run before anything else — handles Velopack's install/uninstall/update hooks and may exit the
		// process immediately without returning.
		VelopackApp.Build().Run();

		ConfigureEncoding();

		var command = args.Length > 0 && !args[0].StartsWith('-') ? args[0] : "serve";
		if (command != "serve")
		{
			await Console.Error.WriteLineAsync($"Unknown command '{command}'. Usage: {NameAndPaths.Application.Name} [serve]");
			return 2;
		}

		var bootstrapConfiguration = new ConfigurationBuilder()
			.SetBasePath(NameAndPaths.BasePath)
			.AddJsonFile("appsettings.json")
			.AddEnvironmentVariables()
			.AddCommandLine(args)
			.Build();

		// The pipe name becomes the lock's file name, so it must be a plain name. `--pipe` lets tests run a real
		// daemon beside the developer's own. Only the command line counts: a PIPE environment variable must not.
		var pipe = new ConfigurationBuilder().AddCommandLine(args).Build()["pipe"] ?? PipeName.Current;
		if (!PipeNameFormat().IsMatch(pipe))
		{
			await Console.Error.WriteLineAsync($"Invalid pipe name '{pipe}': use only letters, digits, '_' and '-'.");
			return 2;
		}

		// The lock guards only the daemon, and its scope is the pipe's.
		using var instanceLock = new SingleInstanceLock(NameAndPaths.AppLocker.LockPath(pipe),
			NameAndPaths.AppLocker.PidPath);
		if (!instanceLock.TryAcquire())
		{
			await Console.Error.WriteLineAsync(
				$"{NameAndPaths.Application.Name} daemon is already running for this user (PID: {instanceLock.ReadPid()}). Exiting.");
			return 0;
		}

		var systemLog = BootstrapSystemLogger(bootstrapConfiguration);
		SystemLogs.Prune(Path.GetDirectoryName(systemLog.Path)!, systemLog.Path, SystemLogs.Kept);
		NameAndPaths.InitializeDirectories();

		Directory.CreateDirectory(NameAndPaths.DataFolder.FolderPath);
		var database = new SqliteConnectionStringBuilder(NameAndPaths.DataFolder.DataFile.ConnectionString);
		Infrastructure.Generation.Registration.MigrateDatabase(database);
		Registration.MigrateDatabase(database);

		PrintMetadata();
		RegisterExceptionHandlers();

		try
		{
			Log.Information("Daemon starting... (PID: {ProcessId})", Environment.ProcessId);
			var services = new ServiceCollection();
			Composition.Compose(services, bootstrapConfiguration, new DaemonOptions { PipeName = pipe }, systemLog);
			await using var provider = services.BuildServiceProvider();

			using var stop = new CancellationTokenSource();
			using var interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, context =>
			{
				context.Cancel = true;
				stop.Cancel();
			});
			using var terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, context =>
			{
				context.Cancel = true;
				stop.Cancel();
			});

			await Daemon.RunAsync(provider, IdleTimeout, stop.Token).ConfigureAwait(false);
			return 0;
		}
		catch (Exception ex)
		{
			Log.Fatal(ex, "Fatal exception in Main");
			return 1;
		}
		finally
		{
			Log.Information("Goodbye!");
			await Log.CloseAndFlushAsync().ConfigureAwait(false);
		}
	}

	/// <summary>Configures stderr to use UTF-8 so Serilog console output is transmitted correctly.</summary>
	private static void ConfigureEncoding()
	{
		Console.SetError(new StreamWriter(
			Console.OpenStandardError(),
			new UTF8Encoding(false),
			leaveOpen: true) { AutoFlush = true });
	}

	/// <summary>
	///     Configures the global Serilog logger (numbered file + stderr sinks) for pre-DI logging. Entries reach the
	///     clients through the returned log once the daemon attaches its publisher.
	/// </summary>
	private static DaemonLog BootstrapSystemLogger(IConfiguration configuration)
	{
		var systemLogDirectory = NameAndPaths.LogsFolder.SystemPath;
		Directory.CreateDirectory(systemLogDirectory);
		var log = new DaemonLog(Path.Combine(systemLogDirectory, $"{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.log"));

		var level = configuration.GetValue("Logging:System:MinimumLevel", LogEventLevel.Information);
		var serilogLogger = new LoggerConfiguration()
			.MinimumLevel.Is(level)
			.Enrich.FromLogContext()
			.Enrich.WithExceptionDetails()
			.Enrich.WithProperty("LoggerName", "System")
			.Enrich.WithProperty("Scope", "Global")
			.WriteTo.Sink(new NumberedFileSink(log.Path, new FileLogFormatter([]), log.Write))
			.WriteTo.Console(new ConsoleLogFormatter(), standardErrorFromLevel: LogEventLevel.Verbose)
			.CreateLogger();

		Log.Logger = serilogLogger;
		return log;
	}

	/// <summary>Prints the ASCII art banner and build metadata to the system log.</summary>
	private static void PrintMetadata()
	{
		var assembly = typeof(Program).Assembly;
		var version =
			assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
			?? assembly.GetName().Version?.ToString()
			?? "unknown";
		var gcInfo = GC.GetGCMemoryInfo();
		var appDrive = new DriveInfo(Path.GetPathRoot(AppContext.BaseDirectory)!);

		foreach (var line in Banner.Split('\n')) Log.Information(line);
		PrintLine();
		Log.Information(
			$"{NameAndPaths.Application.Name} v{version} ({(NameAndPaths.Portable ? "portable" : "installed")})");
		PrintLine();

		Log.Information("System Information");
		PrintKeyValue("Machine", Environment.MachineName);
		PrintKeyValue("OS", RuntimeInformation.OSDescription);
		PrintKeyValue("OS Version", Environment.OSVersion.Version);
		PrintKeyValue("OS Architecture", RuntimeInformation.OSArchitecture);
		PrintKeyValue("Runtime", RuntimeInformation.FrameworkDescription);
		PrintKeyValue("Runtime Identifier", RuntimeInformation.RuntimeIdentifier);
		PrintKeyValue("CLR", Environment.Version);
		PrintKeyValue("Process Architecture", RuntimeInformation.ProcessArchitecture);
		PrintKeyValue("Process ID", Environment.ProcessId);
		PrintKeyValue("Process Name",
			Environment.ProcessPath is { } path
				? Path.GetFileNameWithoutExtension(path)
				: "Unknown");
		PrintKeyValue("Logical CPUs", Environment.ProcessorCount);
		PrintKeyValue("64-bit OS", Environment.Is64BitOperatingSystem);
		PrintKeyValue("64-bit Process", Environment.Is64BitProcess);

		Log.Information("GC");
		PrintKeyValue("Server GC", GCSettings.IsServerGC);
		PrintKeyValue("Latency Mode", GCSettings.LatencyMode);
		PrintKeyValue(
			"Memory Limit",
			$"{gcInfo.TotalAvailableMemoryBytes / 1024d / 1024 / 1024:F2} GiB");
		PrintKeyValue(
			"Heap Size",
			$"{gcInfo.HeapSizeBytes / 1024d / 1024:F2} MiB");

		Log.Information("Localization");
		PrintKeyValue("Time Zone", TimeZoneInfo.Local.DisplayName);
		PrintKeyValue("Time Zone ID", TimeZoneInfo.Local.Id);
		PrintKeyValue("Culture", CultureInfo.CurrentCulture.Name);
		PrintKeyValue("UI Culture", CultureInfo.CurrentUICulture.Name);

		Log.Information("Storage");
		PrintKeyValue("Application Drive", appDrive.Name);
		PrintKeyValue("Drive Format", appDrive.DriveFormat);
		PrintKeyValue(
			"Total Space",
			$"{appDrive.TotalSize / 1024d / 1024 / 1024:F2} GiB");
		PrintKeyValue(
			"Free Space",
			$"{appDrive.AvailableFreeSpace / 1024d / 1024 / 1024:F2} GiB");

		Log.Information("Paths");
		PrintKeyValue("Working Directory", Environment.CurrentDirectory);
		PrintKeyValue("Base Directory", AppContext.BaseDirectory);
		PrintKeyValue("Command Line", Environment.CommandLine);

		PrintLine();
		return;

		static void PrintKeyValue(string key, object? value)
		{
			Log.Information($"\t{key,-22}: {value}");
		}

		static void PrintLine()
		{
			Log.Information("────────────────────────────────────────────────────────");
		}
	}

	/// <summary>Registers process-wide unhandled exception and task exception handlers.</summary>
	private static void RegisterExceptionHandlers()
	{
		AppDomain.CurrentDomain.UnhandledException += (_, e) =>
		{
			if (e.ExceptionObject is Exception ex)
				Log.Fatal(ex, "Unhandled AppDomain exception. IsTerminating: {IsTerminating}",
					e.IsTerminating);
		};

		TaskScheduler.UnobservedTaskException += (_, e) =>
		{
			Log.Fatal(e.Exception, "Unobserved Task exception.");
#if !DEBUG
            e.SetObserved();
#endif
		};
	}
}