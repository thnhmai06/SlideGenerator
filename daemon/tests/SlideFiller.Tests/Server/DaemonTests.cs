/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Tests
 * File: DaemonTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.IO.Pipes;
using System.Text.Json;
using FluentAssertions;
using Mediator;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SlideFiller.Application.Documents.Messages;
using SlideFiller.Application.Documents.Ports;
using SlideFiller.Application.Generation.Messages;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Generation.Services;
using SlideFiller.Application.Logging.Models;
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Application.Workflows.Models;
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Application.Workflows.Services;
using SlideFiller.Client;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Workflows;
using SlideFiller.Protocol;
using SlideFiller.Server;
using StreamJsonRpc;
using Xunit;

namespace SlideFiller.Tests.Server;

/// <summary>Tests of the daemon and its clients over a real pipe.</summary>
public sealed class DaemonTests
{
	/// <summary>What client A does to a workflow, client B sees; a request answers its sender.</summary>
	[Fact]
	public async Task Events_WorkflowControlledByA_AreSeenByB()
	{
		await using var daemon = DaemonHarness.Start();
		await using var a = await daemon.ConnectAsync();
		await using var b = await daemon.ConnectAsync();

		var workflow = await daemon.StartWorkflowAsync();
		await workflow.Job.Started.Task.WaitAsync(DaemonHarness.Timeout);

		await b.WaitForAsync(e => e is WorkflowAdded added && added.Workflow.Id == workflow.Id);
		var progress = await b.WaitForAsync(e => e is JobProgressed p && p.Id == workflow.Id && p.Current == 1);
		((JobProgressed)progress).Phase.Should().Be("Gated");

		(await a.Client.SendAsync(new PauseWorkflow(workflow.Id))).Should().Be(ControlOutcome.Done);
		await b.WaitForAsync(e => e is WorkflowStatusChanged s && s.Id == workflow.Id &&
		                          s.Status == WorkflowStatus.Paused);

		var listed = await a.Client.SendAsync(new ListWorkflows(WorkflowFilter.Active));
		listed.Should().ContainSingle(view => view.Id == workflow.Id && view.Status == WorkflowStatus.Paused);
	}

	/// <summary>
	///     A line the workflow log announces reaches every client as <c>workflow.logWritten</c>, and
	///     <c>workflow.getLogs</c> answers with the entries after a number, <see langword="null" /> for an unknown workflow.
	/// </summary>
	[Fact]
	public async Task LogEntries_AnnouncedByTheLog_ReachClientsAndTheRequest()
	{
		await using var daemon = DaemonHarness.Start();
		Action<LogEntry>? announce = null;
		daemon.Port<IFileLoggerFactory>()
			.When(logs => logs.CreateFile(Arg.Any<string>(), Arg.Any<IReadOnlyList<string>?>(),
				Arg.Any<Action<LogEntry>?>()))
			.Do(call => announce = call.ArgAt<Action<LogEntry>?>(2));
		await using var a = await daemon.ConnectAsync();
		await using var b = await daemon.ConnectAsync();
		var first = new LogEntry(1, DateTimeOffset.UtcNow, LogLevel.Information, null, null, "started", null);
		var second = new LogEntry(2, DateTimeOffset.UtcNow, LogLevel.Error, 0, 12, "failed", "System.IOException: x");
		daemon.Port<ILogFileReader>().ReadAll(Arg.Any<string>()).Returns([first, second]);

		var workflow = await daemon.StartWorkflowAsync();
		await workflow.Job.Started.Task.WaitAsync(DaemonHarness.Timeout);
		announce!(second);

		var seen = (WorkflowLogWritten)await b.WaitForAsync(e =>
			e is WorkflowLogWritten written && written.Id == workflow.Id);
		seen.Entry.Should().Be(second);
		(await a.Client.SendAsync(new GetWorkflowLogs(workflow.Id, 1))).Should().Equal(second);
		(await a.Client.SendAsync(new GetWorkflowLogs(WorkflowId.New(), 0))).Should().BeNull();
	}

	/// <summary>The entry crosses the wire as flat camelCase properties with the level as a name.</summary>
	[Fact]
	public async Task Send_GetWorkflowLogs_AnswersFlatCamelCaseEntries()
	{
		await using var daemon = DaemonHarness.Start();
		using var raw = await RawAsync(daemon);
		var entry = new LogEntry(2, DateTimeOffset.UtcNow, LogLevel.Warning, 0, 12, "no image", null);
		daemon.Port<ILogFileReader>().ReadAll(Arg.Any<string>()).Returns([entry]);
		var workflow = await daemon.StartWorkflowAsync();

		var answer = await raw.InvokeAsync<JsonElement>(RpcContract.SendMethod, "workflow.getLogs",
			JsonSerializer.SerializeToElement(new { id = new { value = workflow.Id.Value }, after = 0 }));

		var line = answer[0];
		line.EnumerateObject().Select(p => p.Name).Should()
			.BeEquivalentTo("number", "timestamp", "level", "job", "row", "message", "error");
		(line.GetProperty("level").GetString(), line.GetProperty("job").GetInt32(), line.GetProperty("row").GetInt32())
			.Should().Be(("Warning", 0, 12));
		line.GetProperty("error").ValueKind.Should().Be(JsonValueKind.Null);
	}

	/// <summary>A value the message record rejects (whitespace save folder) is an invalid body, not a handler failure.</summary>
	[Fact]
	public async Task Send_InvalidRequestValue_FailsWithInvalidBody()
	{
		await using var daemon = DaemonHarness.Start();
		using var raw = await RawAsync(daemon);

		var body = JsonSerializer.SerializeToElement(new
		{
			request = new { recipe = new { }, name = "x", outputType = "Pptx", saveFolder = "  " }
		});
		var error = await Assert.ThrowsAsync<RemoteInvocationException>(() =>
			raw.InvokeAsync<JsonElement>(RpcContract.SendMethod, "generation.start", body));

		error.ErrorCode.Should().Be(RpcContract.InvalidBody);
	}

	/// <summary>A client gets back the case the planner answered, started or blocked, not an empty object.</summary>
	[Fact]
	public async Task SendAsync_StartGeneration_ReturnsTheCaseTheDaemonAnswered()
	{
		await using var daemon = DaemonHarness.Start();
		await using var client = await daemon.ConnectAsync();
		var request = new Request(new Recipe([]), "Test", PresentationType.Pptx, Path.GetTempPath());
		var id = WorkflowId.New();
		var planner = daemon.Port<IGenerationPlanner>();
		planner.StartAsync(Arg.Any<Request>(), Arg.Any<CancellationToken>()).Returns(new StartResult.Started(id));

		(await client.Client.SendAsync(new StartGeneration(request))).Should().Be(new StartResult.Started(id));

		planner.StartAsync(Arg.Any<Request>(), Arg.Any<CancellationToken>()).Returns(new StartResult.Blocked([]));
		(await client.Client.SendAsync(new StartGeneration(request))).Should().BeOfType<StartResult.Blocked>();
	}

	/// <summary>A body written by hand in camelCase reaches the handler, nested values included.</summary>
	[Fact]
	public async Task Send_HandWrittenCamelCaseBody_ReachesTheHandler()
	{
		await using var daemon = DaemonHarness.Start();
		using var raw = await RawAsync(daemon);
		var folder = Path.GetFullPath(Path.GetTempPath());
		var id = WorkflowId.New();
		var planner = daemon.Port<IGenerationPlanner>();
		planner.StartAsync(Arg.Is<Request>(r => r.Recipe.Mappings.Count == 0 && r.OutputType == PresentationType.Pptx &&
		                                        r.SaveFolder == folder && r.AllowLocalPaths),
			Arg.Any<CancellationToken>()).Returns(new StartResult.Started(id));
		var body = JsonSerializer.SerializeToElement(new
		{
			request = new { recipe = new { }, name = "x", outputType = "Pptx", saveFolder = folder, allowLocalPaths = true }
		});

		var answer = await raw.InvokeAsync<JsonElement>(RpcContract.SendMethod, "generation.start", body);

		answer.GetProperty("type").GetString().Should().Be("Started");
		answer.GetProperty("workflowId").ToString().Should().Contain(id.ToString());
	}

	/// <summary>A name outside the catalog is an error, and the connection keeps working.</summary>
	[Fact]
	public async Task Send_UnknownMessage_FailsAndConnectionSurvives()
	{
		await using var daemon = DaemonHarness.Start();
		await using var client = await daemon.ConnectAsync();
		using var raw = await RawAsync(daemon);

		var error = await Assert.ThrowsAsync<RemoteInvocationException>(() =>
			raw.InvokeAsync<JsonElement>(RpcContract.SendMethod, "System.IO.File",
				JsonSerializer.SerializeToElement(1)));
		error.ErrorCode.Should().Be(RpcContract.UnknownMessage);

		(await client.Client.SendAsync(new ListWorkflows(WorkflowFilter.Active))).Should().BeEmpty();
		(await raw.InvokeAsync<JsonElement>(RpcContract.SendMethod, "workflow.list",
			JsonSerializer.SerializeToElement(new ListWorkflows(WorkflowFilter.Active), ProtocolJson.Options)))
			.GetArrayLength().Should().Be(0);
	}

	/// <summary>A body that is not the message is an error, and the connection keeps working.</summary>
	[Fact]
	public async Task Send_InvalidBody_FailsAndConnectionSurvives()
	{
		await using var daemon = DaemonHarness.Start();
		using var raw = await RawAsync(daemon);

		var error = await Assert.ThrowsAsync<RemoteInvocationException>(() =>
			raw.InvokeAsync<JsonElement>(RpcContract.SendMethod, "workflow.pause",
				JsonSerializer.SerializeToElement(new { id = "not an id" })));
		error.ErrorCode.Should().Be(RpcContract.InvalidBody);

		(await Assert.ThrowsAsync<RemoteInvocationException>(() =>
			raw.InvokeAsync<JsonElement>(RpcContract.SendMethod, "workflow.pause",
				JsonSerializer.SerializeToElement<object?>(null)))).ErrorCode.Should().Be(RpcContract.InvalidBody);

		(await raw.InvokeAsync<JsonElement>(RpcContract.SendMethod, "workflow.list",
			JsonSerializer.SerializeToElement(new ListWorkflows(WorkflowFilter.Active), ProtocolJson.Options)))
			.GetArrayLength().Should().Be(0);
	}

	/// <summary>The client turns a refused request into a typed exception.</summary>
	[Fact]
	public async Task SendAsync_UnlistedRequest_ThrowsArgumentException()
	{
		await using var daemon = DaemonHarness.Start();
		await using var client = await daemon.ConnectAsync();

		var act = () => client.Client.SendAsync(new Unlisted());

		await act.Should().ThrowAsync<ArgumentException>();
	}

	/// <summary>A failing handler becomes a <see cref="DaemonException" /> for its caller only.</summary>
	[Fact]
	public async Task SendAsync_FailingHandler_ThrowsDaemonException()
	{
		await using var daemon = DaemonHarness.Start();
		await using var client = await daemon.ConnectAsync();

		daemon.Port<IWorkbookService>().SummarizeWorkbookAsync(default!, default)
			.ThrowsAsyncForAnyArgs(new FileNotFoundException("gone"));

		var act = () => client.Client.SendAsync(new SummarizeWorkbook(new WorkbookIdentifier("/missing.xlsx")));

		var error = (await act.Should().ThrowAsync<DaemonException>()).Which;
		error.Code.Should().Be(RpcContract.HandlerFailed);
		error.Message.Should().Contain("gone");
		(await client.Client.SendAsync(new ListWorkflows(WorkflowFilter.Active))).Should().BeEmpty();
	}

	/// <summary>A client's shutdown request ends the daemon's run, and the running workflow is left paused and flushed.</summary>
	[Fact]
	public async Task Shutdown_ClientRequest_EndsTheRunAndPausesTheWorkflow()
	{
		await using var daemon = DaemonHarness.Start(daemon: true);
		await using var client = await daemon.ConnectAsync();
		var workflow = await daemon.StartWorkflowAsync();
		await workflow.Job.Started.Task.WaitAsync(DaemonHarness.Timeout);

		await client.Client.ShutdownAsync().WaitAsync(DaemonHarness.Timeout);
		await daemon.Run.WaitAsync(DaemonHarness.Timeout);

		workflow.Status.Should().Be(WorkflowStatus.Paused);
		var store = daemon.Port<IWorkflowStore>();
		await store.Received().SetStatusAsync(workflow.Id, WorkflowStatus.Paused, Arg.Any<DateTimeOffset?>());
		await store.Received().FlushAsync();
	}

	/// <summary>Asking twice is harmless: the second request neither fails nor starts anything.</summary>
	[Fact]
	public async Task Shutdown_RequestedTwice_IsHarmless()
	{
		await using var daemon = DaemonHarness.Start(daemon: true);
		var sender = daemon.Port<ISender>();

		await sender.Send(new ShutdownDaemon(), TestContext.Current.CancellationToken);
		await sender.Send(new ShutdownDaemon(), TestContext.Current.CancellationToken);

		await daemon.Run.WaitAsync(DaemonHarness.Timeout);
	}

	/// <summary>A client that disconnects does not stop a running workflow.</summary>
	[Fact]
	public async Task Disconnect_ClientGone_WorkflowKeepsRunning()
	{
		await using var daemon = DaemonHarness.Start();
		var a = await daemon.ConnectAsync();
		var workflow = await daemon.StartWorkflowAsync();
		await workflow.Job.Started.Task.WaitAsync(DaemonHarness.Timeout);

		await a.DisposeAsync();
		await Eventually(() => daemon.Server.ClientCount == 0);

		workflow.Status.Should().Be(WorkflowStatus.Running);
		workflow.Job.Cancelled.Should().BeFalse();
		workflow.Job.Gate.TrySetResult();
		await workflow.WaitIdleAsync().WaitAsync(DaemonHarness.Timeout);
		workflow.Status.Should().Be(WorkflowStatus.Complete);
	}

	/// <summary>A client that falls too far behind is disconnected; the workflow and new clients carry on.</summary>
	[Fact]
	public async Task Broadcast_ClientQueueFull_DisconnectsThatClient()
	{
		await using var daemon = DaemonHarness.Start(1);
		await using var slow = await daemon.ConnectAsync();
		daemon.Server.ClientCount.Should().Be(1);
		var workflow = await daemon.StartWorkflowAsync();
		await workflow.Job.Started.Task.WaitAsync(DaemonHarness.Timeout);

		// A burst from one thread: the pump needs an asynchronous write per event, so a queue of one overflows.
		var events = daemon.Port<IEventPublisher>();
		for (var i = 0; i < 5_000 && !slow.DisconnectedSignal.Task.IsCompleted; i++)
			events.Publish(new JobProgressed(workflow.Id, 0, "Burst", i, null));

		await slow.DisconnectedSignal.Task.WaitAsync(DaemonHarness.Timeout);
		await Eventually(() => daemon.Server.ClientCount == 0);
		workflow.Status.Should().Be(WorkflowStatus.Running);
		await using var fresh = await daemon.ConnectAsync();
		// A request that causes no event: with a queue of one, a few events would disconnect this client as well.
		(await fresh.Client.SendAsync(new ListWorkflows(WorkflowFilter.All))).Should().ContainSingle();
	}

	/// <summary>
	///     A client that sends a broken frame and drops must not leave an unobserved task exception behind, and
	///     the daemon must go on serving other clients.
	/// </summary>
	[Fact]
	public async Task Connect_BrokenFrameThenDrop_LeavesNoUnobservedException()
	{
		await using var daemon = DaemonHarness.Start();
		var unobserved = new List<Exception>();

		void Record(object? sender, UnobservedTaskExceptionEventArgs e)
		{
			if (e.Exception.ToString().Contains("StreamJsonRpc", StringComparison.Ordinal))
				lock (unobserved)
				{
					unobserved.Add(e.Exception);
				}
		}

		TaskScheduler.UnobservedTaskException += Record;
		try
		{
			await using (var pipe = new NamedPipeClientStream(".", daemon.PipeName,
				             PipeDirection.InOut, PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous))
			{
				await pipe.ConnectAsync((int)DaemonHarness.Timeout.TotalMilliseconds);
				// A 4-byte big-endian length, then a body that is not JSON.
				await pipe.WriteAsync(new byte[] { 0, 0, 0, 5, (byte)'x', (byte)'x', (byte)'x', (byte)'x', (byte)'x' });
				await pipe.FlushAsync();
			}

			await Eventually(() => daemon.Server.ClientCount == 0);
			for (var i = 0; i < 3; i++)
			{
				GC.Collect();
				GC.WaitForPendingFinalizers();
				await Task.Delay(50);
			}
		}
		finally
		{
			TaskScheduler.UnobservedTaskException -= Record;
		}

		lock (unobserved)
		{
			unobserved.Should().BeEmpty();
		}

		await using var fresh = await daemon.ConnectAsync();
		(await fresh.Client.SendAsync(new ListWorkflows(WorkflowFilter.All))).Should().NotBeNull();
	}

	/// <summary>
	///     Stopping the daemon while clients are connected closes their sessions without leaving a task exception behind.
	/// </summary>
	[Fact]
	public async Task Stop_ClientsConnected_LeavesNoUnobservedException()
	{
		var unobserved = new List<Exception>();

		void Record(object? sender, UnobservedTaskExceptionEventArgs e)
		{
			if (e.Exception.ToString().Contains(nameof(ClientSession), StringComparison.Ordinal))
				lock (unobserved)
				{
					unobserved.Add(e.Exception);
				}
		}

		TaskScheduler.UnobservedTaskException += Record;
		try
		{
			for (var i = 0; i < 20; i++)
			{
				var daemon = DaemonHarness.Start();
				var clients = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => daemon.ConnectAsync()));
				await daemon.DisposeAsync();
				foreach (var client in clients)
					await client.DisposeAsync();
			}

			for (var i = 0; i < 3; i++)
			{
				GC.Collect();
				GC.WaitForPendingFinalizers();
				await Task.Delay(50);
			}
		}
		finally
		{
			TaskScheduler.UnobservedTaskException -= Record;
		}

		lock (unobserved)
		{
			unobserved.Should().BeEmpty();
		}
	}

	/// <summary>
	///     Clients that connect and leave at once must not end the accept loop. Windows reports such a client as an
	///     <see cref="IOException" /> of the accept, so this test can only fail there.
	/// </summary>
	[Fact]
	public async Task Connect_ClientsLeavingAtOnce_KeepsServing()
	{
		await using var daemon = DaemonHarness.Start();

		for (var i = 0; i < 100; i++)
			await using (await DaemonClient.ConnectAsync(daemon.PipeName, DaemonHarness.Timeout))
			{
			}

		await using var client = await daemon.ConnectAsync();
		(await client.Client.SendAsync(new ListWorkflows(WorkflowFilter.All))).Should().BeEmpty();
	}

	private static async Task<JsonRpc> RawAsync(DaemonHarness daemon)
	{
		var pipe = new NamedPipeClientStream(".", daemon.PipeName,
			PipeDirection.InOut, PipeOptions.CurrentUserOnly |
			                     PipeOptions.Asynchronous);
		await pipe.ConnectAsync((int)DaemonHarness.Timeout.TotalMilliseconds);
		var rpc = new JsonRpc(new LengthHeaderMessageHandler(pipe, pipe, new SystemTextJsonFormatter()));
		rpc.StartListening();
		return rpc;
	}

	private static async Task Eventually(Func<bool> condition)
	{
		using var timeout = new CancellationTokenSource(DaemonHarness.Timeout);
		while (!condition())
			await Task.Delay(10, timeout.Token);
	}

	private sealed record Unlisted : IRequest<int>;
}