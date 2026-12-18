/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Tests
 * File: DaemonLogTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using Mediator;
using NSubstitute;
using Serilog;
using SlideFiller.Application.Logging.Models;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Protocol;
using SlideFiller.Server;
using Xunit;

namespace SlideFiller.Tests.Server;

/// <summary>The daemon's own log: what it announces, what it answers, and that sending a log cannot start a loop.</summary>
public sealed class DaemonLogTests
{
	/// <summary>
	///     Entries announced as <c>daemon.logWritten</c> and the answer of <c>daemon.getLogs</c> after a number, merged,
	///     leave no gap and no double, and equal the file.
	/// </summary>
	[Fact]
	public async Task Log_EventsAndGetLogs_EqualTheFile()
	{
		await using var daemon = DaemonHarness.Start(log: true);
		await using var client = await daemon.ConnectAsync();
		for (var i = 0; i < 20; i++) daemon.SystemLog.Information("line {I}", i);

		await client.WaitForAsync(e => e is DaemonLogWritten { Entry.Message: "line 19" });
		var all = await client.Client.SendAsync(new GetDaemonLogs(0));
		var fetched = await client.Client.SendAsync(new GetDaemonLogs(10));
		var file = daemon.LogFile;
		var announced = client.Seen.OfType<DaemonLogWritten>().Select(e => e.Entry).ToList();

		file.Select(e => e.Number).Should().Equal(Enumerable.Range(1, file.Count));
		all.Should().Equal(file);
		fetched.Should().Equal(file.Where(e => e.Number > 10));
		announced.Should().Equal(file.Where(e => announced.Any(a => a.Number == e.Number)),
			"what is announced is what the file holds, in its order");
		all.Concat(announced).Select(e => e.Number).Distinct().Order().Should()
			.Equal(Enumerable.Range(1, file.Count), "asking for the log and listening leave no gap and no double");
		file.Should().OnlyContain(e => e.Job == null && e.Row == null);
	}

	/// <summary>
	///     A client whose queue is full is dropped once, while log lines keep coming; the warning about it is a log line
	///     and so an event for every client, the dropped one included, and must not start a chain.
	/// </summary>
	[Fact]
	public async Task Log_ClientQueueFullUnderLogTraffic_IsDroppedOnceWithoutRecursion()
	{
		await using var daemon = DaemonHarness.Start(1, log: true);
		await using var slow = await daemon.ConnectAsync();

		for (var i = 0; i < 5_000 && !slow.DisconnectedSignal.Task.IsCompleted; i++)
			daemon.SystemLog.Information("traffic {I}", i);
		await slow.DisconnectedSignal.Task.WaitAsync(DaemonHarness.Timeout);
		var written = daemon.LogFile.Count;
		await Task.Delay(300);

		var file = daemon.LogFile;
		file.Count(e => e.Message.Contains("fell 1 events behind", StringComparison.Ordinal)).Should().Be(1);
		file.Count.Should().BeLessThan(written + 10, "nothing keeps writing once the client is gone");
		await using var fresh = await daemon.ConnectAsync();
		(await fresh.Client.SendAsync(new GetDaemonLogs(0))).Should().NotBeEmpty();
	}

	/// <summary>The daemon says why it stopped, told apart by what fired: a signal, a client or the idle time.</summary>
	[Theory]
	[InlineData("signal", "a stop signal")]
	[InlineData("client", "a client asked for it")]
	[InlineData("idle", "no client and no running workflow")]
	public async Task Stop_Reason_IsLogged(string how, string reason)
	{
		await using var daemon = DaemonHarness.Start(daemon: true, log: true,
			idle: how == "idle" ? TimeSpan.FromMilliseconds(300) : null);
		await using var client = await daemon.ConnectAsync();
		if (how == "idle") await client.DisposeAsync();
		if (how == "signal") await daemon.StopAsync();
		if (how == "client") await client.Client.ShutdownAsync().WaitAsync(DaemonHarness.Timeout);

		await daemon.Run.WaitAsync(DaemonHarness.Timeout);

		daemon.LogFile.Select(e => e.Message).Should().ContainSingle(m => m.StartsWith("Stopping: ", StringComparison.Ordinal))
			.Which.Should().Contain(reason);
		daemon.LogFile.Select(e => e.Message).Should().Contain(m => m.StartsWith("Ready on pipe", StringComparison.Ordinal))
			.And.Contain(m => m.StartsWith("Recovered 0 workflows", StringComparison.Ordinal));
	}

	/// <summary>
	///     The warning about a client that fell behind is itself an event for every session, its own included. The session
	///     is cancelled before the warning, so the event it meets again is dropped quietly and the warning is written once.
	/// </summary>
	[Fact]
	public void Enqueue_QueueFull_CancelsBeforeWarningSoTheWarningCannotRepeat()
	{
		var logger = new ReentrantLogger();
		var session = new ClientSession(new MemoryStream(), Substitute.For<ISender>(), 1, logger);
		logger.OnWarning = () => session.Enqueue(new WireEvent("daemon.logWritten", default));

		session.Enqueue(new WireEvent("daemon.logWritten", default));
		session.Enqueue(new WireEvent("daemon.logWritten", default));

		logger.Warnings.Should().Be(1);
	}

	private sealed class ReentrantLogger : Microsoft.Extensions.Logging.ILogger
	{
		public int Warnings { get; private set; }

		public Action? OnWarning { get; set; }

		public IDisposable? BeginScope<TState>(TState state) where TState : notnull
		{
			return null;
		}

		public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel)
		{
			return true;
		}

		public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId,
			TState state, Exception? exception, Func<TState, Exception?, string> formatter)
		{
			if (++Warnings < 20) OnWarning?.Invoke();
		}
	}
}
