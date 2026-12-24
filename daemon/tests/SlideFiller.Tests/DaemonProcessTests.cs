/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Tests
 * File: DaemonProcessTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.ComponentModel;
using System.Diagnostics;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using SlideFiller.Client;
using SlideFiller.Infrastructure.Logging.Services;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Generation.Services;
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Domain.Workflows.Workflows;
using SlideFiller.Infrastructure.Generation;
using SlideFiller.Infrastructure.Workflows;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Settings;
using Xunit;

namespace SlideFiller.Tests;

/// <summary>
///     Starts the real daemon process on a unique pipe and a temporary user folder, so it can run beside a
///     developer's own daemon, and checks how it behaves as a process: the single-instance guard and shutdown.
/// </summary>
public sealed class DaemonProcessTests : IAsyncLifetime
{
	private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);
	private readonly string _pipe = $"SlideFiller-test-{Guid.NewGuid():N}"[..28];
	private readonly List<Process> _started = [];
	private readonly string _user = Path.Combine(Path.GetTempPath(), $"sg-daemon-{Guid.NewGuid():N}");

	/// <inheritdoc />
	public ValueTask InitializeAsync()
	{
		return ValueTask.CompletedTask;
	}

	/// <inheritdoc />
	public ValueTask DisposeAsync()
	{
		foreach (var process in _started)
		{
			try
			{
				if (!process.HasExited) process.Kill(true);
			}
			catch (InvalidOperationException)
			{
			}

			process.Dispose();
		}

		try
		{
			if (Directory.Exists(_user)) Directory.Delete(_user, true);
			File.Delete(Path.Combine(
				Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SlideFiller",
				$"{_pipe}.lock"));
		}
		catch (IOException)
		{
		}

		return ValueTask.CompletedTask;
	}

	/// <summary>Runs the daemon's own assembly through <c>dotnet</c>, which works on every platform.</summary>
	private Process StartDaemon()
	{
		var host = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } path ? path : "dotnet";
		var info = new ProcessStartInfo(host)
		{
			RedirectStandardError = true,
			RedirectStandardOutput = true
		};
		info.ArgumentList.Add(typeof(SingleInstanceLock).Assembly.Location);
		info.ArgumentList.Add("--pipe");
		info.ArgumentList.Add(_pipe);
		info.Environment["SLIDEFILLER_USER_PATH"] = _user;

		var process = Process.Start(info)!;
		_started.Add(process);
		process.OutputDataReceived += (_, _) => { };
		process.ErrorDataReceived += (_, _) => { };
		process.BeginOutputReadLine();
		process.BeginErrorReadLine();
		return process;
	}

	private async Task<Process> StartListeningDaemonAsync()
	{
		var process = StartDaemon();
		await using var client = await DaemonClient.ConnectAsync(_pipe, Timeout);
		return process;
	}

	/// <summary>
	///     A second daemon on the same pipe must exit quietly with code 0 while the first one keeps running.
	/// </summary>
	[Fact]
	public async Task Start_SecondDaemonOnSamePipe_ExitsWithZeroAndLeavesFirstRunning()
	{
		var first = await StartListeningDaemonAsync();

		var second = StartDaemon();
		using var cts = new CancellationTokenSource(Timeout);
		await second.WaitForExitAsync(cts.Token);

		second.ExitCode.Should().Be(0);
		first.HasExited.Should().BeFalse();
	}

	/// <summary>
	///     A shutdown request stops the daemon with exit code 0 on every OS, and a new daemon can take the pipe right after.
	/// </summary>
	[Fact]
	public async Task Shutdown_ClientRequest_ExitsWithZeroAndFreesThePipe()
	{
		var daemon = await StartListeningDaemonAsync();

		await using (var client = await DaemonClient.ConnectAsync(_pipe, Timeout))
		{
			await client.ShutdownAsync().WaitAsync(Timeout);
		}

		using var cts = new CancellationTokenSource(Timeout);
		await daemon.WaitForExitAsync(cts.Token);

		daemon.ExitCode.Should().Be(0);
		var next = await StartListeningDaemonAsync();
		next.HasExited.Should().BeFalse();
	}

	/// <summary>
	///     SIGTERM must stop the daemon cleanly: exit code 0, not an abort.
	/// </summary>
	[Fact]
	public async Task Stop_Sigterm_ExitsWithZero()
	{
		Assert.SkipWhen(OperatingSystem.IsWindows(), "SIGTERM does not exist on Windows.");
		var daemon = await StartListeningDaemonAsync();

		using var kill = Process.Start("kill", ["-TERM", daemon.Id.ToString()])!;
		await kill.WaitForExitAsync();
		using var cts = new CancellationTokenSource(Timeout);
		await daemon.WaitForExitAsync(cts.Token);

		daemon.ExitCode.Should().Be(0);
	}

	/// <summary>
	///     The real process writes its log in the user folder, keeps only the newest twenty files, says why it stopped,
	///     writes nothing below Information, and a client learns where the log of the run it is connected to is.
	/// </summary>
	[Fact]
	public async Task Log_ProcessRun_IsNumberedPrunedAndServedToClients()
	{
		var folder = Path.Combine(_user, "Logs", "System");
		Directory.CreateDirectory(folder);
		foreach (var i in Enumerable.Range(1, 25))
			await File.WriteAllTextAsync(Path.Combine(folder, $"2001-01-{i:00}_00-00-00.log"), "");
		var daemon = await StartListeningDaemonAsync();

		string logPath;
		await using (var client = await DaemonClient.ConnectAsync(_pipe, Timeout))
		{
			logPath = (await client.GetInfoAsync().WaitAsync(Timeout)).LogPath;
			await client.ShutdownAsync().WaitAsync(Timeout);
		}

		using var cts = new CancellationTokenSource(Timeout);
		await daemon.WaitForExitAsync(cts.Token);

		var files = Directory.GetFiles(folder, "*.log");
		files.Should().HaveCount(SystemLogs.Kept);
		logPath.Should().Be(files.OrderDescending().First());
		var file = new SystemLogReader().ReadAll(logPath).ToList();
		file.Select(e => e.Number).Should().Equal(Enumerable.Range(1, file.Count).Select(n => (long)n));
		file.Should().NotContain(e => e.Level < LogLevel.Information);
		file.Select(e => e.Message).Should().Contain(m => m.StartsWith("Ready on pipe", StringComparison.Ordinal))
			.And.Contain(m =>
				m.StartsWith("Stopping: ", StringComparison.Ordinal) &&
				m.Contains("a client asked for it", StringComparison.Ordinal));
	}

	/// <summary>The example of <c>PROTOCOL.md</c> lists the runs of a real daemon and follows it until it stops.</summary>
	[Fact]
	public async Task ProtocolExample_RunsAgainstARealDaemon()
	{
		Assert.SkipWhen(OperatingSystem.IsWindows(), "The example connects to a Unix socket.");
		var root = new DirectoryInfo(AppContext.BaseDirectory);
		while (root!.GetFiles("PROTOCOL.md").Length == 0) root = root.Parent;
		var document = await File.ReadAllTextAsync(Path.Combine(root.FullName, "PROTOCOL.md"));
		var code = document.Split("```python\n")[1].Split("\n```")[0];
		Directory.CreateDirectory(_user);
		var script = Path.Combine(_user, "example.py");
		await File.WriteAllTextAsync(script, code);
		await StartListeningDaemonAsync();

		var start = new ProcessStartInfo("python3", [script]) { RedirectStandardOutput = true };
		start.Environment["SLIDEFILLER_PIPE"] = _pipe;
		Process example;
		try
		{
			example = Process.Start(start)!;
		}
		catch (Win32Exception)
		{
			Assert.Skip("python3 is not installed.");
			return;
		}

		using (example)
		{
			(await example.StandardOutput.ReadLineAsync().WaitAsync(Timeout)).Should().Be("revision 0");
			await using (var client = await DaemonClient.ConnectAsync(_pipe, Timeout))
			{
				await client.ShutdownAsync().WaitAsync(Timeout);
			}

			(await example.StandardOutput.ReadToEndAsync().WaitAsync(Timeout)).Should().EndWith("closed\n");
			await example.WaitForExitAsync().WaitAsync(Timeout);
			example.ExitCode.Should().Be(0);
		}
	}

	/// <summary>A file that is no database is set aside, replacing an older one, and the daemon starts with a new one.</summary>
	[Fact]
	public async Task Start_DamagedDatabase_SetsItAsideAndKeepsTheFolders()
	{
		var database = InUser("Runs", "Data.db");
		WriteFile(database, "this is not a database, and it is long enough to have a header");
		WriteFile(InUser("Runs", "Data.broken.db"), "older");
		WriteFile(InUser("Runs", "Working", "gone", "a.pptx"), "x");

		var (runs, log) = await RunOnceAsync();

		runs.Should().BeEmpty();
		(await File.ReadAllTextAsync(InUser("Runs", "Data.broken.db"))).Should().StartWith("this is not a database");
		log.Should().Contain("Data.broken.db");
		File.Exists(InUser("Runs", "Working", "gone", "a.pptx")).Should().BeTrue();
	}

	/// <summary>Damage that only shows when the rows are read sets the database aside too.</summary>
	[Fact]
	public async Task Start_DamagedRows_SetsTheDatabaseAside()
	{
		await StoreRunsAsync([.. Enumerable.Range(1, 200).Select(i => ($"run{i:000}", true))]);
		var database = InUser("Runs", "Data.db");
		var bytes = await File.ReadAllBytesAsync(database);
		// The last pages hold rows; the schema and the migration history are at the front.
		bytes.AsSpan(bytes.Length - 3 * 4096).Fill(0xFF);
		await File.WriteAllBytesAsync(database, bytes);

		var (runs, _) = await RunOnceAsync();

		runs.Should().BeEmpty();
		File.Exists(InUser("Runs", "Data.broken.db")).Should().BeTrue();
	}

	/// <summary>A row that cannot be read skips its run only, and nothing is cleaned away.</summary>
	[Fact]
	public async Task Start_OneUnreadableRun_ServesTheOthersAndKeepsTheFolders()
	{
		await StoreRunsAsync(("good", true), ("bad", false));
		WriteFile(InUser("Runs", "Cache", "gone", "a"), "x");

		var (runs, log) = await RunOnceAsync();

		runs.Should().Equal("good");
		log.Should().Contain("bad");
		File.Exists(InUser("Runs", "Cache", "gone", "a")).Should().BeTrue();
	}

	/// <summary>Folders of no stored run are removed, and those of a stored one stay.</summary>
	[Fact]
	public async Task Start_OrphanFolders_RemovesThemAndKeepsThoseOfRuns()
	{
		await StoreRunsAsync(("good", true));
		foreach (var root in new[] { "Cache", "Working" })
		foreach (var run in new[] { "good", "gone" })
			WriteFile(InUser("Runs", root, run, "a"), "x");

		await RunOnceAsync();

		foreach (var root in new[] { "Cache", "Working" })
		{
			Directory.Exists(InUser("Runs", root, "good")).Should().BeTrue();
			Directory.Exists(InUser("Runs", root, "gone")).Should().BeFalse();
		}
	}

	/// <summary>Settings that are not JSON are set aside before defaults are written.</summary>
	[Fact]
	public async Task Start_BrokenSettings_SetsThemAsideAndWritesDefaults()
	{
		var settings = InUser("Settings", "UserSettings.json");
		WriteFile(settings, "{ broken");

		await RunOnceAsync();

		(await File.ReadAllTextAsync(InUser("Settings", "UserSettings.broken.json"))).Should().Be("{ broken");
		(await File.ReadAllTextAsync(settings)).Should().Contain("Application");
	}

	/// <summary>Settings without read permission are never written over; an update is refused.</summary>
	[Fact]
	public async Task Start_UnreadableSettings_LeavesTheFileAlone()
	{
		Assert.SkipWhen(OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess,
			"Needs a file its owner cannot read.");
		if (OperatingSystem.IsWindows()) return;
		var settings = InUser("Settings", "UserSettings.json");
		WriteFile(settings, "mine");
		File.SetUnixFileMode(settings, UnixFileMode.None);
		var daemon = await StartListeningDaemonAsync();

		await using (var client = await DaemonClient.ConnectAsync(_pipe, Timeout))
		{
			var update = () => client.UpdateSettingsAsync(new SettingPatch
				{ Performance = new SettingPatch.PerformancePatch { MaxConcurrentWorksheets = 7 } }).WaitAsync(Timeout);
			await update.Should().ThrowAsync<DaemonException>();
			await client.ShutdownAsync().WaitAsync(Timeout);
		}

		using var cts = new CancellationTokenSource(Timeout);
		await daemon.WaitForExitAsync(cts.Token);
		File.SetUnixFileMode(settings, UnixFileMode.UserRead | UnixFileMode.UserWrite);
		(await File.ReadAllTextAsync(settings)).Should().Be("mine");
	}

	/// <summary>A database that cannot be opened stays where it is, and the log says why the daemon ended.</summary>
	[Fact]
	public async Task Start_MigrationFails_LogsItAndKeepsTheDatabase()
	{
		// A folder in the place of the database: SQLite cannot open it, and it is not damage.
		Directory.CreateDirectory(InUser("Runs", "Data.db"));

		var daemon = StartDaemon();
		using var cts = new CancellationTokenSource(Timeout);
		await daemon.WaitForExitAsync(cts.Token);

		daemon.ExitCode.Should().Be(1);
		ReadLog().Should().Contain("SQLite Error");
		Directory.Exists(InUser("Runs", "Data.db")).Should().BeTrue();
		File.Exists(InUser("Runs", "Data.broken.db")).Should().BeFalse();
	}

	private string InUser(params string[] parts)
	{
		return Path.Combine([_user, .. parts]);
	}

	private static void WriteFile(string path, string content)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllText(path, content);
	}

	private string ReadLog()
	{
		return string.Concat(Directory.GetFiles(InUser("Logs", "System"), "*.log").Select(File.ReadAllText));
	}

	/// <summary>Starts a daemon, asks for its runs, stops it and reads its log.</summary>
	private async Task<(IReadOnlyList<string> Runs, string Log)> RunOnceAsync()
	{
		var daemon = await StartListeningDaemonAsync();
		IReadOnlyList<string> runs;
		await using (var client = await DaemonClient.ConnectAsync(_pipe, Timeout))
		{
			runs = [.. (await client.ListRunsAsync().WaitAsync(Timeout)).Runs.Select(run => run.Name)];
			await client.ShutdownAsync().WaitAsync(Timeout);
		}

		using var cts = new CancellationTokenSource(Timeout);
		await daemon.WaitForExitAsync(cts.Token);
		return (runs, ReadLog());
	}

	/// <summary>Stores paused-to-be runs as a daemon would have; an unreadable one has an input that is not JSON.</summary>
	private async Task StoreRunsAsync(params (string Name, bool Readable)[] runs)
	{
		Directory.CreateDirectory(InUser("Runs"));
		var database = new SqliteConnectionStringBuilder { DataSource = InUser("Runs", "Data.db"), Pooling = false };
		Infrastructure.Workflows.Registration.MigrateDatabase(database);

		var services = new ServiceCollection();
		services.AddLogging();
		services.AddGenerationServices();
		services.AddWorkflowServices();
		services.AddSingleton(database);
		await using var provider = services.BuildServiceProvider();
		var codec = provider.GetRequiredService<IStateCodec>();
		var store = provider.GetRequiredService<IWorkflowStore>();
		var now = DateTimeOffset.UtcNow;
		foreach (var (name, readable) in runs)
		{
			var plan = new OutputPlan(
				new WorksheetSource(new WorkbookIdentifier(InUser("data.xlsx")), new WorksheetIdentifier("Sheet1"),
					null, null),
				new PresentationSource(new PresentationIdentifier(InUser("template.pptx")), new SlideIdentifier(1)),
				[], [], InUser("out", name, "Sheet1.pptx"), false)
			{
				WorkbookName = "data", Name = "Sheet1"
			};
			var input = new GenerationInput(new GenerationRequest(name, InUser("out"), OutputType.Pptx, false, false,
				new Recipe([])), [plan]);
			await store.AddAsync(
				new WorkflowRecord(name, GenerationRun.KindName, readable ? codec.Write(input) : "{", 1, 1, now, null),
				[new JobRecord(name, "data/Sheet1", "worksheet", Status.Paused, 1, 1, 0, null, null, "{}", now)]);
		}
	}
}
