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

using System.Diagnostics;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using SlideFiller.Application.Logging.Models;
using SlideFiller.Client;
using SlideFiller.Infrastructure.Logging.Services;
using SlideFiller.Protocol;
using SlideFiller.Server;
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
	///     writes nothing below Information, and a client can read the log of the run it is connected to.
	/// </summary>
	[Fact]
	public async Task Log_ProcessRun_IsNumberedPrunedAndServedToClients()
	{
		var folder = Path.Combine(_user, "Logs", "System");
		Directory.CreateDirectory(folder);
		foreach (var i in Enumerable.Range(1, 25))
			await File.WriteAllTextAsync(Path.Combine(folder, $"2001-01-{i:00}_00-00-00.log"), "");
		var daemon = await StartListeningDaemonAsync();

		IReadOnlyList<LogEntry> served;
		await using (var client = await DaemonClient.ConnectAsync(_pipe, Timeout))
		{
			served = await client.SendAsync(new GetDaemonLogs(0)).WaitAsync(Timeout);
			await client.ShutdownAsync().WaitAsync(Timeout);
		}

		using var cts = new CancellationTokenSource(Timeout);
		await daemon.WaitForExitAsync(cts.Token);

		var files = Directory.GetFiles(folder, "*.log");
		files.Should().HaveCount(SystemLogs.Kept);
		var file = new SystemLogReader().ReadAll(files.OrderDescending().First()).Select(DaemonLog.Entry).ToList();
		file.Select(e => e.Number).Should().Equal(Enumerable.Range(1, file.Count));
		file.Should().NotContain(e => e.Level < LogLevel.Information);
		file.Select(e => e.Message).Should().Contain(m => m.StartsWith("Ready on pipe", StringComparison.Ordinal))
			.And.Contain(m =>
				m.StartsWith("Stopping: ", StringComparison.Ordinal) &&
				m.Contains("a client asked for it", StringComparison.Ordinal));
		served.Should().Equal(file.Take(served.Count)).And
			.Contain(e => e.Message.StartsWith("Ready on pipe", StringComparison.Ordinal));
	}
}