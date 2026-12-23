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

using System.Diagnostics;
using System.IO.Pipes;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using SlideFiller.Protocol.Contract;
using SlideFiller.Server;
using Xunit;

namespace SlideFiller.Tests.Server;

/// <summary>The daemon's own log: what it announces and that sending a log cannot start a loop.</summary>
public sealed class DaemonLogTests
{
	/// <summary>What is announced as <c>daemon.logWritten</c> is what the file holds, in its order and with no gap.</summary>
	[Fact]
	public async Task Log_Events_EqualTheFile()
	{
		await using var daemon = DaemonHarness.Start(log: true);
		await using var client = await daemon.ConnectAsync();
		for (var i = 0; i < 20; i++) daemon.SystemLog.Information("line {I}", i);

		await client.WaitForAsync(e => e is DaemonLogWritten { Line.Message: "line 19" });
		var file = daemon.LogFile;
		var announced = client.Seen.OfType<DaemonLogWritten>().Select(e => e.Line).ToList();

		file.Select(e => e.Number).Should().Equal(Enumerable.Range(1, file.Count).Select(n => (long)n));
		announced.Should().Equal(file.Select(WireModels.Line).SkipWhile(e => e.Number < announced[0].Number)
			.Take(announced.Count));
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
		(await fresh.Client.ListWorkflowsAsync()).Should().NotBeNull();
	}

	/// <summary>
	///     A client that hangs keeps its connection open and reads nothing, so writing to it never ends. It is still
	///     dropped once it falls behind, and it cannot keep the daemon from stopping.
	/// </summary>
	[Theory]
	[InlineData(50)]
	[InlineData(1_000_000)]
	public async Task Client_ThatNeverReads_IsDroppedAndDoesNotBlockTheStop(int capacity)
	{
		await using var daemon = DaemonHarness.Start(capacity, true, true);
		await using var hung = new NamedPipeClientStream(".", daemon.PipeName, PipeDirection.InOut,
			PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
		await hung.ConnectAsync(TestContext.Current.CancellationToken).WaitAsync(DaemonHarness.Timeout,
			TestContext.Current.CancellationToken);
		await Until(() => daemon.LogFile.Any(e => e.Message.StartsWith("A client connected", StringComparison.Ordinal)));
		// More than any system keeps in the buffer of a pipe.
		var line = new string('x', 20_000);
		for (var i = 0; i < 200; i++) daemon.SystemLog.Information("{Line}", line);

		if (capacity == 50)
			await Until(() => daemon.LogFile.Any(e =>
				e.Message.StartsWith("A client disconnected", StringComparison.Ordinal)));

		await daemon.StopAsync().WaitAsync(DaemonHarness.Timeout, TestContext.Current.CancellationToken);
		await daemon.Run.WaitAsync(DaemonHarness.Timeout, TestContext.Current.CancellationToken);

		static async Task Until(Func<bool> condition)
		{
			var start = Stopwatch.StartNew();
			while (!condition())
			{
				start.Elapsed.Should().BeLessThan(DaemonHarness.Timeout);
				await Task.Delay(20, TestContext.Current.CancellationToken);
			}
		}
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

		daemon.LogFile.Select(e => e.Message).Should()
			.ContainSingle(m => m.StartsWith("Stopping: ", StringComparison.Ordinal))
			.Which.Should().Contain(reason);
		daemon.LogFile.Select(e => e.Message).Should()
			.Contain(m => m.StartsWith("Ready on pipe", StringComparison.Ordinal))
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
		var session = new ClientSession(new MemoryStream(), new Router(), 1, logger);
		logger.OnWarning = () => session.Enqueue(new WireEvent("daemon.logWritten", default));

		session.Enqueue(new WireEvent("daemon.logWritten", default));
		session.Enqueue(new WireEvent("daemon.logWritten", default));

		logger.Warnings.Should().Be(1);
	}

	private sealed class ReentrantLogger : ILogger
	{
		public int Warnings { get; private set; }

		public Action? OnWarning { get; set; }

		public IDisposable? BeginScope<TState>(TState state) where TState : notnull
		{
			return null;
		}

		public bool IsEnabled(LogLevel logLevel)
		{
			return true;
		}

		public void Log<TState>(LogLevel logLevel, EventId eventId,
			TState state, Exception? exception, Func<TState, Exception?, string> formatter)
		{
			if (++Warnings < 20) OnWarning?.Invoke();
		}
	}
}