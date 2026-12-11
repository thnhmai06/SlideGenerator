/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows.Tests
 * File: RunnerEventTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideGenerator.Application.Workflows.Messages;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;
using Xunit;

namespace SlideGenerator.Application.Workflows.Tests;

/// <summary>Tests of the events the runner publishes, of what a job's save and show do, and of how jobs fail.</summary>
public sealed class RunnerEventTests
{
	private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	private static IEnumerable<WorkflowStatus> Statuses(Rig rig)
	{
		return rig.Events.All.OfType<WorkflowStatusChanged>().Select(e => e.Status);
	}

	/// <summary>A pause publishes Running, then Paused.</summary>
	[Fact]
	public async Task Pause_Running_PublishesRunningThenPaused()
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("pause-events");
		var job = workflow.Put(new TestJob("job", (self, _, ct) => self.BlockAsync(ct)));
		await rig.Runtime.StartAsync(workflow);
		await job.Started.Task.WaitAsync(Limit, Ct);

		await workflow.PauseAsync();

		Statuses(rig).Should().Equal(WorkflowStatus.Running, WorkflowStatus.Paused);
	}

	/// <summary>A resume publishes Running again and the final status when the job then completes.</summary>
	[Fact]
	public async Task Resume_Paused_PublishesRunningThenComplete()
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("resume-events");
		var job = workflow.Put(new TestJob("job", Bodies.BlockThenFinish()));
		await rig.Runtime.StartAsync(workflow);
		await job.Started.Task.WaitAsync(Limit, Ct);
		await workflow.PauseAsync();

		await workflow.ResumeAsync();
		await workflow.WaitIdleAsync().WaitAsync(Limit, Ct);

		Statuses(rig).Should().Equal(WorkflowStatus.Running, WorkflowStatus.Paused, WorkflowStatus.Running,
			WorkflowStatus.Complete);
	}

	/// <summary>A stop publishes Running, then Cancelled.</summary>
	[Fact]
	public async Task Stop_Running_PublishesRunningThenCancelled()
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("stop-events");
		var job = workflow.Put(new TestJob("job", (self, _, ct) => self.BlockAsync(ct)));
		await rig.Runtime.StartAsync(workflow);
		await job.Started.Task.WaitAsync(Limit, Ct);

		await workflow.StopAsync();

		Statuses(rig).Should().Equal(WorkflowStatus.Running, WorkflowStatus.Cancelled);
	}

	/// <summary>Saving a state publishes the progress described from that state.</summary>
	[Fact]
	public async Task Save_State_PublishesDescribedProgress()
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("save-progress");
		workflow.Put(new DescribedJob((self, _) => self.Save(3, false)));

		await rig.RunAsync(workflow);

		rig.Events.All.OfType<JobProgressed>().Select(e => (e.Id, e.Job, e.Phase, e.Current, e.Total)).Should()
			.Equal((workflow.Id, 0, "phase", 3, 10));
	}

	/// <summary>Showing a state publishes the progress but does not save the state.</summary>
	[Fact]
	public async Task Show_State_PublishesProgressWithoutSaving()
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("show-progress");
		var job = workflow.Put(new DescribedJob((self, _) =>
		{
			self.ShowValue(4);
			return Task.CompletedTask;
		}));

		await rig.RunAsync(workflow);

		rig.Events.All.OfType<JobProgressed>().Select(e => (e.Phase, e.Current, e.Total)).Should()
			.Equal(("phase", 4, 10));
		job.State.Should().Be(default(Counter));
	}

	/// <summary>A save that is not durable is queued, so it does not need the store's immediate write.</summary>
	[Fact]
	public async Task Save_NotDurable_DoesNotUseImmediateWrite()
	{
		var rig = new Rig();
		rig.Store.FailSaveNow = record => record.State.Contains("13");
		var workflow = new TestWorkflow("buffered");
		var job = workflow.Put(new TestJob("job", (self, _, _) => self.Save(13)));

		await rig.RunAsync(workflow);

		job.Status.Should().Be(JobStatus.Complete);
		rig.Store.Job(workflow.Id, 0)!.State.Should().Contain("13");
	}

	/// <summary>A job that is cancelled for a reason other than a pause or stop has failed, not been interrupted.</summary>
	[Fact]
	public async Task Run_JobCancelsItself_FailsJob()
	{
		var workflow = new TestWorkflow("self-cancel");
		var job = workflow.Put(new TestJob("job", (_, _, _) => throw new OperationCanceledException()));
		workflow.Put(new TestJob("sibling"));

		await new Rig().RunAsync(workflow);

		job.Status.Should().Be(JobStatus.Failed);
		workflow.Status.Should().Be(WorkflowStatus.Failed);
	}
}
