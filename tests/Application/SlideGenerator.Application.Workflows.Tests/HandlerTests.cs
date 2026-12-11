/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows.Tests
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
using NSubstitute;
using SlideGenerator.Application.Logging.Models;
using SlideGenerator.Application.Logging.Ports;
using SlideGenerator.Application.Storage.Ports;
using SlideGenerator.Application.Workflows.Handlers;
using SlideGenerator.Application.Workflows.Messages;
using SlideGenerator.Application.Workflows.Models;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Domain.Workflows.Control;
using SlideGenerator.Domain.Workflows.Workflows;
using Xunit;

namespace SlideGenerator.Application.Workflows.Tests;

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

	/// <summary>An unknown workflow has no detail.</summary>
	[Fact]
	public async Task Handle_GetUnknownWorkflow_ReturnsNull()
	{
		var rig = new Rig();
		var handler =
			new GetWorkflowHandler(rig.Runtime, Substitute.For<IWorkspace>(), Substitute.For<ILogFileReader>());

		(await handler.Handle(new GetWorkflow(WorkflowId.New(), true), Ct)).Should().BeNull();
	}

	/// <summary>The log file is read only when logs are asked for, from the workflow's own file.</summary>
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task Handle_GetWorkflow_ReadsLogsOnlyWhenAsked(bool includeLogs)
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("quick");
		workflow.Put(new TestJob("job"));
		await rig.RunAsync(workflow);
		var workspace = Substitute.For<IWorkspace>();
		workspace.WorkflowLogFolder.Returns("logs");
		var entry = new LogEntry { Timestamp = DateTimeOffset.UtcNow, Path = "p", Level = "INF", Info = "hi" };
		var reader = Substitute.For<ILogFileReader>();
		reader.ReadAll(WorkflowLog.PathOf("logs", workflow.Id)).Returns([entry]);

		var detail = await new GetWorkflowHandler(rig.Runtime, workspace, reader)
			.Handle(new GetWorkflow(workflow.Id, includeLogs), Ct);

		detail!.Workflow.Id.Should().Be(workflow.Id);
		detail.Logs.Should().Equal(includeLogs ? [entry] : []);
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