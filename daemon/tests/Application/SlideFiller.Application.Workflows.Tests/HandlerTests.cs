/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Workflows.Tests
 * File: HandlerTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using Mediator;
using Microsoft.Extensions.Logging;
using NSubstitute;
using SlideFiller.Application.Logging.Models;
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Application.Storage.Ports;
using SlideFiller.Application.Workflows.Handlers;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Application.Workflows.Models;
using SlideFiller.Application.Workflows.Services;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Workflows;
using Xunit;

namespace SlideFiller.Application.Workflows.Tests;

/// <summary>Tests of the workflow message handlers over a real <c>Runtime</c> with in-memory fakes.</summary>
public sealed class HandlerTests
{
	private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	private static async Task<TestWorkflow> StartBlockedAsync(Rig rig)
	{
		var workflow = new TestWorkflow("blocked");
		var job = workflow.Put(new TestJob("job", (self, _, ct) => self.BlockAsync(ct)));
		await rig.Runtime.StartAsync(workflow);
		await job.Started.Task.WaitAsync(Limit, Ct);
		return workflow;
	}

	/// <summary>An unknown id is reported as not found, not as a refusal.</summary>
	[Fact]
	public async Task Handle_ControlOfUnknownWorkflow_ReturnsNotFound()
	{
		var rig = new Rig();
		var id = WorkflowId.New();

		(await new PauseWorkflowHandler(rig.Runtime).Handle(new PauseWorkflow(id), Ct)).Should()
			.Be(ControlOutcome.NotFound);
		(await new ResumeWorkflowHandler(rig.Runtime).Handle(new ResumeWorkflow(id), Ct)).Should()
			.Be(ControlOutcome.NotFound);
		(await new StopWorkflowHandler(rig.Runtime).Handle(new StopWorkflow(id), Ct)).Should()
			.Be(ControlOutcome.NotFound);
	}

	/// <summary>A running workflow pauses, resumes and stops through the handlers.</summary>
	[Fact]
	public async Task Handle_PauseThenStopRunningWorkflow_ReturnsDone()
	{
		var rig = new Rig();
		var workflow = await StartBlockedAsync(rig);

		(await new PauseWorkflowHandler(rig.Runtime).Handle(new PauseWorkflow(workflow.Id), Ct)).Should()
			.Be(ControlOutcome.Done);
		workflow.Status.Should().Be(WorkflowStatus.Paused);
		(await new StopWorkflowHandler(rig.Runtime).Handle(new StopWorkflow(workflow.Id), Ct)).Should()
			.Be(ControlOutcome.Done);
		workflow.Status.Should().Be(WorkflowStatus.Cancelled);
	}

	/// <summary>Resuming a workflow that is not paused is refused.</summary>
	[Fact]
	public async Task Handle_ResumeFinishedWorkflow_ReturnsNotAllowed()
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("quick");
		workflow.Put(new TestJob("job"));
		await rig.RunAsync(workflow);

		(await new ResumeWorkflowHandler(rig.Runtime).Handle(new ResumeWorkflow(workflow.Id), Ct)).Should()
			.Be(ControlOutcome.NotAllowed);
	}

	/// <summary>PauseAll counts only the workflows that actually paused.</summary>
	[Fact]
	public async Task Handle_PauseAll_CountsOnlyRunningWorkflows()
	{
		var rig = new Rig();
		await StartBlockedAsync(rig);
		var finished = new TestWorkflow("quick");
		finished.Put(new TestJob("job"));
		await rig.RunAsync(finished);

		var paused = await new PauseAllHandler(rig.Runtime).Handle(new PauseAll(), Ct);

		paused.Should().Be(1);
	}

	/// <summary>StopAll counts every unfinished workflow it stopped and leaves finished ones alone.</summary>
	[Fact]
	public async Task Handle_StopAll_CountsOnlyUnfinishedWorkflows()
	{
		var rig = new Rig();
		await StartBlockedAsync(rig);
		var finished = new TestWorkflow("quick");
		finished.Put(new TestJob("job"));
		await rig.RunAsync(finished);

		var stopped = await new StopAllHandler(rig.Runtime).Handle(new StopAll(), Ct);

		stopped.Should().Be(1);
		finished.Status.Should().Be(WorkflowStatus.Complete);
	}

	/// <summary>Deleting an unknown workflow returns false; a known one is removed and announced.</summary>
	[Fact]
	public async Task Handle_DeleteWorkflow_ReportsWhetherItExisted()
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("quick");
		workflow.Put(new TestJob("job"));
		await rig.RunAsync(workflow);
		var handler = new DeleteWorkflowHandler(rig.Runtime);

		(await handler.Handle(new DeleteWorkflow(WorkflowId.New()), Ct)).Should().BeFalse();
		(await handler.Handle(new DeleteWorkflow(workflow.Id), Ct)).Should().BeTrue();

		rig.Runtime.Find(workflow.Id).Should().BeNull();
		rig.Events.All.OfType<WorkflowDeleted>().Should().ContainSingle(e => e.Id == workflow.Id);
	}

	/// <summary>DeleteFinished removes finished workflows and keeps the running one.</summary>
	[Fact]
	public async Task Handle_DeleteFinished_KeepsUnfinishedWorkflows()
	{
		var rig = new Rig();
		var running = await StartBlockedAsync(rig);
		var finished = new TestWorkflow("quick");
		finished.Put(new TestJob("job"));
		await rig.RunAsync(finished);

		var deleted = await new DeleteFinishedHandler(rig.Runtime).Handle(new DeleteFinished(), Ct);

		deleted.Should().Be(1);
		rig.Runtime.Find(running.Id).Should().NotBeNull();
		rig.Runtime.Find(finished.Id).Should().BeNull();
	}

	/// <summary>The filter splits workflows into active and finished.</summary>
	[Theory]
	[InlineData(WorkflowFilter.Active, 1, "blocked")]
	[InlineData(WorkflowFilter.Finished, 1, "quick")]
	[InlineData(WorkflowFilter.All, 2, null)]
	public async Task Handle_ListWorkflows_AppliesFilter(WorkflowFilter filter, int count, string? name)
	{
		var rig = new Rig();
		await StartBlockedAsync(rig);
		var finished = new TestWorkflow("quick");
		finished.Put(new TestJob("job"));
		await rig.RunAsync(finished);

		var views = await new ListWorkflowsHandler(rig.Runtime).Handle(new ListWorkflows(filter), Ct);

		views.Should().HaveCount(count);
		if (name is not null) views.Single().Name.Should().Be(name);
	}

	/// <summary>An unknown workflow has no snapshot, and a known one answers its own.</summary>
	[Fact]
	public async Task Handle_GetWorkflow_ReturnsTheSnapshotOrNull()
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("quick");
		workflow.Put(new TestJob("job"));
		await rig.RunAsync(workflow);
		var handler = new GetWorkflowHandler(rig.Runtime);

		(await handler.Handle(new GetWorkflow(WorkflowId.New()), Ct)).Should().BeNull();
		(await handler.Handle(new GetWorkflow(workflow.Id), Ct))!.Id.Should().Be(workflow.Id);
	}

	/// <summary>The log of a workflow comes from its own file, only the entries after the given number.</summary>
	[Theory]
	[InlineData(0, 3)]
	[InlineData(2, 1)]
	[InlineData(3, 0)]
	public async Task Handle_GetWorkflowLogs_ReturnsTheEntriesAfterTheNumber(int after, int count)
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("quick");
		workflow.Put(new TestJob("job"));
		await rig.RunAsync(workflow);
		var workspace = Substitute.For<IWorkspace>();
		workspace.WorkflowLogFolder.Returns("logs");
		var reader = Substitute.For<ILogFileReader>();
		reader.ReadAll(WorkflowLog.PathOf("logs", workflow.Id)).Returns(Enumerable.Range(1, 3)
			.Select(n => new LogEntry(n, DateTimeOffset.UtcNow, LogLevel.Information, null, null, $"line {n}", null))
			.ToList());

		var entries = await new GetWorkflowLogsHandler(rig.Runtime, workspace, reader)
			.Handle(new GetWorkflowLogs(workflow.Id, after), Ct);

		entries!.Select(e => e.Number).Should().Equal(Enumerable.Range(after + 1, count));
	}

	/// <summary>An unknown workflow has no log, which is not the same as an empty one.</summary>
	[Fact]
	public async Task Handle_GetWorkflowLogs_UnknownWorkflow_ReturnsNull()
	{
		var handler = new GetWorkflowLogsHandler(new Rig().Runtime, Substitute.For<IWorkspace>(),
			Substitute.For<ILogFileReader>());

		(await handler.Handle(new GetWorkflowLogs(WorkflowId.New(), 0), Ct)).Should().BeNull();
	}

	/// <summary>The publisher stamps the event with its clock and forwards it to Mediator.</summary>
	[Fact]
	public void Publish_Event_StampsClockTimeAndForwards()
	{
		var publisher = Substitute.For<IPublisher>();
		publisher.Publish(Arg.Any<WorkflowDeleted>(), Arg.Any<CancellationToken>()).Returns(ValueTask.CompletedTask);
		var now = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
		var clock = Substitute.For<TimeProvider>();
		clock.GetUtcNow().Returns(now);
		var id = WorkflowId.New();

		new EventPublisher(new Lazy<IPublisher>(publisher), clock).Publish(new WorkflowDeleted(id));

		publisher.Received(1).Publish(Arg.Is<WorkflowDeleted>(e => e.Id == id && e.Timestamp == now),
			Arg.Any<CancellationToken>());
	}
}