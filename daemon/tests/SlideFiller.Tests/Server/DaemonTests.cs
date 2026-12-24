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
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Application.Documents.Ports;
using SlideFiller.Application.Generation.Services;
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Client;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Workflows;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Images.Cropping;
using SlideFiller.Domain.Settings;
using SlideFiller.Application.Settings.Ports;
using SlideFiller.Protocol;
using SlideFiller.Protocol.Contract;
using SlideFiller.Shared;
using AllRowFilter = SlideFiller.Protocol.Contract.AllRowFilter;
using AppLine = SlideFiller.Application.Logging.Models.LogLine;
using AppPreview = SlideFiller.Application.Documents.Ports.SlidePreview;
using AppRequest = SlideFiller.Application.Generation.Models.GenerationRequest;
using CompileFailed = SlideFiller.Domain.Generation.Jobs.CompileFailed;
using WorksheetRef = SlideFiller.Protocol.Contract.WorksheetRef;
using LogLine = SlideFiller.Protocol.Contract.LogLine;
using Messages = SlideFiller.Application.Workflows.Messages;
using Point = SlideFiller.Protocol.Contract.Point;
using WorkbookFile = SlideFiller.Protocol.Contract.WorkbookFile;
using SlideFiller.Server;
using StreamJsonRpc;
using StreamJsonRpc.Protocol;
using Xunit;

namespace SlideFiller.Tests.Server;

/// <summary>Tests of the daemon and its clients over a real pipe.</summary>
public sealed class DaemonTests
{
	/// <summary>A client that leaves at once does not cut off the one that is just connecting.</summary>
	[Fact]
	public async Task Connect_WhileOthersLeaveAtOnce_IsAnswered()
	{
		await using var daemon = DaemonHarness.Start();

		for (var round = 0; round < 300; round++)
		{
			await using (await DaemonClient.ConnectAsync(daemon.PipeName, DaemonHarness.Timeout))
			{
			}

			await using var client = await DaemonClient.ConnectAsync(daemon.PipeName, DaemonHarness.Timeout);
			(await client.ListRunsAsync().WaitAsync(DaemonHarness.Timeout)).Runs.Should().BeEmpty();
		}
	}

	/// <summary>What client A does to a workflow, client B sees; a request answers its sender.</summary>
	[Fact]
	public async Task Events_WorkflowControlledByA_AreSeenByB()
	{
		await using var daemon = DaemonHarness.Start();
		await using var a = await daemon.ConnectAsync();
		await using var b = await daemon.ConnectAsync();

		var workflow = await daemon.StartWorkflowAsync();
		await workflow.Job.Started.Task.WaitAsync(DaemonHarness.Timeout);

		var id = workflow.Name;
		await b.WaitForAsync(e => e is RunAdded added && added.Run.Name == id);
		var progress = await b.WaitForAsync(e =>
			e is WorksheetChanged changed && changed.Run == id && changed.Worksheet.Current == 1);
		((WorksheetChanged)progress).Worksheet.Total.Should().Be(2);

		(await a.Client.PauseRunsAsync([id])).Should().Equal(new RunOutcome(id, Outcome.Accepted));
		await b.WaitForAsync(e => e is RunChanged c && c.Run.Name == id &&
		                          c.Run.Status == Status.Paused);

		var listed = await a.Client.ListRunsAsync();
		listed.Runs.Should().ContainSingle(run => run.Name == id && run.Status == Status.Paused);
	}

	/// <summary>A change of settings reaches the clients under a revision that a later read answers with.</summary>
	[Fact]
	public async Task SettingsChanged_IsToldWithARevisionThatReadingRepeats()
	{
		await using var daemon = DaemonHarness.Start();
		daemon.Port<ISettingManager>().Current.Returns(new Setting());
		await using var client = await daemon.ConnectAsync();
		(await client.Client.GetSettingsAsync()).Revision.Should().Be(0);
		var changed = new Setting { Performance = new Setting.PerformanceSetting { MaxConcurrentWorksheets = 2 } };

		daemon.Port<IEventPublisher>().Publish(new Application.Settings.Messages.SettingsChanged(changed));

		var told = (SettingsChanged)await client.WaitForAsync(e => e is SettingsChanged);
		told.Revision.Should().Be(1);
		var read = await client.Client.GetSettingsAsync();
		read.Revision.Should().Be(1);
		read.Settings.Performance.MaxConcurrentWorksheets.Should().Be(2);
	}

	/// <summary>Refused settings name their fields as the wire does.</summary>
	[Fact]
	public async Task UpdateSettingsAsync_OutOfRange_NamesTheFields()
	{
		await using var daemon = DaemonHarness.Start();
		await using var client = await daemon.ConnectAsync();
		daemon.Port<ISettingManager>().Update(default!).ReturnsForAnyArgs(Task.FromResult<Result<Setting>>(
			new SettingProblem.OutOfRange(["Performance.MaxConcurrentWorksheets"])));

		var act = () => client.Client.UpdateSettingsAsync(new SettingPatch());

		var error = (await act.Should().ThrowAsync<DaemonException>()).Which;
		error.Code.Should().Be(RpcContract.HandlerFailed);
		error.Problem.Should().BeOfType<FieldsProblem>().Which.Fields.Should()
			.Equal("performance.maxConcurrentWorksheets");
	}

	/// <summary>A line the workflow log announces reaches every client as <c>run.logged</c>.</summary>
	[Fact]
	public async Task LogLines_AnnouncedByTheLog_ReachClients()
	{
		await using var daemon = DaemonHarness.Start();
		Action<AppLine>? announce = null;
		daemon.Port<IRunLogFactory>().Open(Arg.Any<string>(), Arg.Any<string>(), Arg.Do<Action<AppLine>>(written => announce = written))
			.Returns(Substitute.For<IRunLog>());
		await using var a = await daemon.ConnectAsync();
		await using var b = await daemon.ConnectAsync();
		var line = new AppLine(2, DateTimeOffset.UtcNow, LogLevel.Error, [], 1, null, "failed", "System.IOException: x");

		var workflow = await daemon.StartWorkflowAsync();
		await workflow.Job.Started.Task.WaitAsync(DaemonHarness.Timeout);
		announce!(line);

		var seen = (RunLogged)await b.WaitForAsync(e =>
			e is RunLogged written && written.Run == workflow.Name);
		seen.Line.Should().Be(new LogLine(2, line.Timestamp, LineLevel.Error,
			new At(workflow.Name, null, null, null), 1, null, "failed", "System.IOException: x"));
	}

	/// <summary>A relative path is an invalid body, not a failure of the daemon.</summary>
	[Fact]
	public async Task Send_RelativePath_FailsWithInvalidBody()
	{
		await using var daemon = DaemonHarness.Start();
		await using var client = await daemon.ConnectAsync();
		var mapping = new Mapping([new SheetSource(new WorkbookFile("a.xlsx"), "S")],
			new TemplateSlide(Path.GetFullPath("a.pptx"), 1), [], []);

		var act = () => client.Client.RunAsync(Request(mapping));

		var error = (await act.Should().ThrowAsync<DaemonException>()).Which;
		error.Code.Should().Be(RpcContract.InvalidBody);
		error.Problem.Type.Should().Be("Protocol.InvalidBody");
		error.Message.Should().Contain("not absolute");
	}

	/// <summary>A client gets back the name of the run the daemon started.</summary>
	[Fact]
	public async Task RunAsync_Generation_ReturnsTheRun()
	{
		await using var daemon = DaemonHarness.Start();
		await using var client = await daemon.ConnectAsync();
		const string run = "Học kỳ 2";
		daemon.Port<IGenerator>().RunAsync(Arg.Any<AppRequest>()).Returns(run);

		(await client.Client.RunAsync(Request())).Should().Be(new RunStarted(run));
	}

	/// <summary>A body written by hand in camelCase reaches the handler, nested values included.</summary>
	[Fact]
	public async Task Send_HandWrittenCamelCaseBody_ReachesTheHandler()
	{
		await using var daemon = DaemonHarness.Start();
		using var raw = await RawAsync(daemon);
		var folder = Path.GetFullPath(Path.GetTempPath());
		const string id = "x";
		daemon.Port<IGenerator>().RunAsync(Arg.Is<AppRequest>(r => r.Recipe.Mappings.Count == 0 &&
		                                                          r.SaveFolder == folder &&
		                                                          r.AllowLocalPaths && r.FillNotes))
			.Returns(id);
		var body = JsonSerializer.SerializeToElement(new
		{
			recipe = new { mappings = Array.Empty<object>() }, name = "x", presentationType = "Ppsx", saveFolder = folder,
			allowLocalPaths = true, fillNotes = true
		});

		var answer = await raw.InvokeAsync<JsonElement>(RpcContract.SendMethod, "generation.run", body);

		answer.GetProperty("run").GetString().Should().Be(id);
	}

	/// <summary>A name outside the catalog is an error, and the connection keeps working.</summary>
	[Fact]
	public async Task Send_UnknownMessage_FailsAndConnectionSurvives()
	{
		await using var daemon = DaemonHarness.Start();
		using var raw = await RawAsync(daemon);

		var error = await Assert.ThrowsAsync<RemoteInvocationException>(() =>
			raw.InvokeAsync<JsonElement>(RpcContract.SendMethod, "System.IO.File",
				JsonSerializer.SerializeToElement(1)));
		error.ErrorCode.Should().Be(RpcContract.UnknownMessage);
		TypeOf(error).Should().Be("Protocol.UnknownMessage");

		(await ListAsync(raw)).GetArrayLength().Should().Be(0);
	}

	/// <summary>A body that is not the message is an error, and the connection keeps working.</summary>
	[Theory]
	[InlineData("run.pause", "null")]
	[InlineData("run.pause", "\"not an object\"")]
	[InlineData("run.pause", "{}")]
	[InlineData("run.pause", "{\"runs\":\"x\"}")]
	[InlineData("run.pause", "{\"runs\":[null]}")]
	[InlineData("run.worksheet.pause", "{\"worksheets\":[null]}")]
	[InlineData("document.workbook.summarize", "{\"path\":\"a.xlsx\"}")]
	[InlineData("document.workbook.summarize", "{\"path\":\"/a.xlsm\"}")]
	[InlineData("document.template.summarize", "{\"path\":\"/a.pptm\"}")]
	[InlineData("document.template.summarize", "{\"path\":\"/a.ppsx\"}")]
	[InlineData("document.workbook.previewRows",
		"{\"workbook\":{\"path\":\"/a.xlsx\"},\"worksheet\":\"S\",\"rowFilter\":{}}")]
	[InlineData("settings.update", "{\"performance\":{\"nope\":1}}")]
	public async Task Send_InvalidBody_FailsAndConnectionSurvives(string message, string body)
	{
		await using var daemon = DaemonHarness.Start();
		using var raw = await RawAsync(daemon);
		using var json = JsonDocument.Parse(body);

		var error = await Assert.ThrowsAsync<RemoteInvocationException>(() =>
			raw.InvokeAsync<JsonElement>(RpcContract.SendMethod, message, json.RootElement));

		error.ErrorCode.Should().Be(RpcContract.InvalidBody);
		TypeOf(error).Should().Be("Protocol.InvalidBody");
		(await ListAsync(raw)).GetArrayLength().Should().Be(0);
	}

	/// <summary>A run that was not started comes back as its problem, with every file and what is in the way.</summary>
	[Fact]
	public async Task RunAsync_CompileFailed_ThrowsWithTheJobs()
	{
		await using var daemon = DaemonHarness.Start();
		await using var client = await daemon.ConnectAsync();
		var job = new Domain.Generation.Jobs.CompiledWorksheet("/in/a.xlsx", "S", "/out/S.pptx", null,
			[new WorkbookProblem.NotFound("/in/a.xlsx")], []);
		daemon.Port<IGenerator>().RunAsync(Arg.Any<AppRequest>()).Returns(new CompileFailed([new Domain.Generation.Jobs.GenerationProblem.NameTaken("x")], [job]));

		var act = () => client.Client.RunAsync(Request());

		var error = (await act.Should().ThrowAsync<DaemonException>()).Which;
		error.Code.Should().Be(RpcContract.HandlerFailed);
		var problem = error.Problem.Should().BeOfType<CompileProblem>().Which;
		problem.Problems.Should().ContainSingle().Which.Should().BeOfType<NameProblem>().Which.Name.Should().Be("x");
		var failed = problem.Worksheets.Should().ContainSingle().Which;
		failed.Problems.Should().ContainSingle().Which.Should().BeOfType<PathProblem>()
			.Which.Type.Should().Be("Workbook.NotFound");
	}

	/// <summary>A slide that cannot be drawn comes with a problem a client can read, beside the others.</summary>
	[Fact]
	public async Task PreviewSlidesAsync_FailedSlide_KeepsItsProblem()
	{
		await using var daemon = DaemonHarness.Start();
		await using var client = await daemon.ConnectAsync();
		var path = Path.GetFullPath("a.pptx");
		daemon.Port<ISlideRenderer>().RenderAsync(default!, default!, default).ReturnsForAnyArgs(
			Task.FromResult<Result<AppPreview[]>>(new[]
			{
				new AppPreview(1, "/p/1.png", null), new AppPreview(9, null, new TemplateProblem.InvalidSlide(path, 9))
			}));

		var previews = await client.Client.PreviewSlidesAsync(path, [1, 9]);

		previews.Select(preview => preview.Path).Should().Equal("/p/1.png", null);
		previews[1].Error.Should().BeOfType<SlideProblem>().Which.Type.Should().Be("Template.InvalidSlide");
	}

	/// <summary>Every request of the library is one the daemon knows and can read.</summary>
	[Fact]
	public async Task Client_EveryCall_IsUnderstoodByTheDaemon()
	{
		await using var daemon = DaemonHarness.Start();
		daemon.Port<ISettingManager>().Current.Returns(new Setting());
		await using var connected = await daemon.ConnectAsync();
		var client = connected.Client;
		var file = new WorkbookFile(Path.GetFullPath("a.xlsx"));
		var template = Path.GetFullPath("a.pptx");
		var filter = new AllRowFilter();
		var mapping = new Mapping([new SheetSource(file, "S", ["A"], filter)], new TemplateSlide(template, 1),
			[new TextMapping(["a"], ["A"])],
			[
				new ImageMapping(["p"], ["B"],
					[new AnchorCrop(new Point(0, 0), new Point(0, 0), AnchorType.Face), new InterestCrop(InterestType.All)])
			]);
		var calls = new Func<Task>[]
		{
			() => client.ListRunsAsync(), () => client.PauseRunsAsync(["a"]),
			() => client.ResumeRunsAsync(["a"]), () => client.StopRunsAsync(["a"]),
			() => client.DeleteRunsAsync(["a"]), () => client.ReorderRunsAsync(["a"], null),
			() => client.PauseWorksheetsAsync([new WorksheetRef("a", "b", "c")]), () => client.ResumeWorksheetsAsync([]),
			() => client.StopWorksheetsAsync([]), () => client.DeleteWorksheetsAsync([]),
			() => client.ReorderWorksheetsAsync("a", [new WorksheetName("b", "c")], null), () => client.CompileAsync(Request(mapping)),
			() => client.RunAsync(Request(mapping)), () => client.SummarizeWorkbookAsync(file),
			() => client.PreviewRowsAsync(new RowsQuery(file, "S", filter)),
			() => client.SummarizeTemplateAsync(template), () => client.PreviewSlidesAsync(template, [1]),
			() => client.GetSettingsAsync(), () => client.GetDefaultSettingsAsync(),
			() => client.UpdateSettingsAsync(new SettingPatch()), () => client.GetUpdateAsync(),
			() => client.CheckUpdateAsync(), () => client.DownloadUpdateAsync(), () => client.GetInfoAsync(),
			() => client.ShutdownAsync()
		};
		calls.Should().HaveCount(MessageCatalog.Requests.Count);

		foreach (var call in calls)
			try
			{
				await call().WaitAsync(DaemonHarness.Timeout);
			}
			// The fakes behind the handlers answer nothing sensible; only the way to them counts here.
			catch (DaemonException exception)
			{
				exception.Code.Should().Be(RpcContract.HandlerFailed);
			}
	}

	/// <summary>A failing handler becomes a <see cref="DaemonException" /> for its caller only.</summary>
	[Fact]
	public async Task SummarizeWorkbookAsync_FailingHandler_ThrowsDaemonFailed()
	{
		await using var daemon = DaemonHarness.Start();
		await using var client = await daemon.ConnectAsync();
		daemon.Port<IWorkbookService>().SummarizeWorkbookAsync(default!, default)
			.ThrowsAsyncForAnyArgs(new FileNotFoundException("gone"));

		var act = () => client.Client.SummarizeWorkbookAsync(new WorkbookFile(Path.GetFullPath("missing.xlsx")));

		var error = (await act.Should().ThrowAsync<DaemonException>()).Which;
		error.Code.Should().Be(RpcContract.HandlerFailed);
		error.Problem.Type.Should().Be("Daemon.Failed");
		error.Message.Should().Contain("gone");
		(await client.Client.ListRunsAsync()).Runs.Should().BeEmpty();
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

		workflow.Status.Should().Be(Status.Paused);
		var store = daemon.Port<IWorkflowStore>();
		store.Received().Save(Arg.Is<JobRecord>(row => row.Workflow == workflow.Name && row.Status == Status.Paused));
		await store.Received().FlushAsync();
	}

	/// <summary>Asking twice is harmless: the second request neither fails nor starts anything.</summary>
	[Fact]
	public async Task Shutdown_RequestedTwice_IsHarmless()
	{
		await using var daemon = DaemonHarness.Start(daemon: true);
		await using var client = await daemon.ConnectAsync();

		await client.Client.ShutdownAsync().WaitAsync(DaemonHarness.Timeout);
		await client.Client.ShutdownAsync().WaitAsync(DaemonHarness.Timeout);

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

		workflow.Status.Should().Be(Status.Running);
		workflow.Job.Cancelled.Should().BeFalse();
		workflow.Job.Gate.TrySetResult();
		await daemon.Runtime.WaitIdleAsync().WaitAsync(DaemonHarness.Timeout);
		workflow.Status.Should().Be(Status.Complete);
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
			events.Publish(new Messages.JobsReordered(workflow.Name, []));

		await slow.DisconnectedSignal.Task.WaitAsync(DaemonHarness.Timeout);
		await Eventually(() => daemon.Server.ClientCount == 0);
		workflow.Status.Should().Be(Status.Running);
		await using var fresh = await daemon.ConnectAsync();
		// A request that causes no event: with a queue of one, a few events would disconnect this client as well.
		(await fresh.Client.ListRunsAsync()).Runs.Should().ContainSingle();
	}

	/// <summary>
	///     A client that sends a broken frame and drops must not leave an unobserved task exception behind, and
	///     the daemon must go on serving other clients.
	/// </summary>
	[Fact]
	public async Task Connect_BrokenFrameThenDrop_LeavesNoUnobservedException()
	{
		await using var daemon = DaemonHarness.Start();
		var unobserved = await UnobservedAsync(async () =>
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
		});

		unobserved.Should().BeEmpty();

		await using var fresh = await daemon.ConnectAsync();
		(await fresh.Client.ListRunsAsync()).Should().NotBeNull();
	}

	/// <summary>A client whose connection is cut in the middle of a message leaves no unobserved task exception behind.</summary>
	[Fact]
	public async Task Client_CutInTheMiddleOfAMessage_LeavesNoUnobservedException()
	{
		var unobserved = await UnobservedAsync(async () =>
		{
			var name = $"SlideFiller-test-{Guid.NewGuid().ToString("N")[..8]}";
			var disconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			await using var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
				PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
			var connected = pipe.WaitForConnectionAsync();
			await using var client = await DaemonClient.ConnectAsync(name, DaemonHarness.Timeout);
			client.Disconnected += () => disconnected.TrySetResult();
			await connected;
			await pipe.WriteAsync(new byte[] { 0, 0, 0, 100, (byte)'{' });
			await pipe.FlushAsync();
			await pipe.DisposeAsync();
			await disconnected.Task.WaitAsync(DaemonHarness.Timeout);
		});

		unobserved.Should().BeEmpty();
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
		(await client.Client.ListRunsAsync()).Runs.Should().BeEmpty();
	}

	// Every failure of a connection in this process that nobody looked at, also of a test that runs beside this one.
	private static async Task<List<Exception>> UnobservedAsync(Func<Task> work)
	{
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
			await work();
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
			return [.. unobserved];
		}
	}

	private static async Task<JsonRpc> RawAsync(DaemonHarness daemon)
	{
		var pipe = new NamedPipeClientStream(".", daemon.PipeName,
			PipeDirection.InOut, PipeOptions.CurrentUserOnly |
			                     PipeOptions.Asynchronous);
		await pipe.ConnectAsync((int)DaemonHarness.Timeout.TotalMilliseconds);
		var rpc = new RawRpc(new LengthHeaderMessageHandler(pipe, pipe, new SystemTextJsonFormatter()));
		rpc.StartListening();
		return rpc;
	}

	private static async Task Eventually(Func<bool> condition)
	{
		using var timeout = new CancellationTokenSource(DaemonHarness.Timeout);
		while (!condition())
			await Task.Delay(10, timeout.Token);
	}

	// What the data of an error says, as a client of another language would read it.
	private static string? TypeOf(RemoteInvocationException error)
	{
		return ((JsonElement)error.DeserializedErrorData!).GetProperty("type").GetString();
	}

	private sealed class RawRpc(IJsonRpcMessageHandler handler) : JsonRpc(handler)
	{
		protected override Type GetErrorDetailsDataType(JsonRpcError error)
		{
			return typeof(JsonElement);
		}
	}

	private static GenerationRequest Request(params Mapping[] mappings)
	{
		return new GenerationRequest("x", Path.GetFullPath(Path.GetTempPath()), Protocol.Contract.ResultType.Pptx, false,
			false, new Protocol.Contract.Recipe(mappings));
	}

	private static Task<JsonElement> ListAsync(JsonRpc raw)
	{
		return raw.InvokeAsync<JsonElement>(RpcContract.SendMethod, "run.list",
			JsonSerializer.SerializeToElement(new { }))
			.ContinueWith(task => task.Result.GetProperty("runs"), TaskScheduler.Default);
	}
}