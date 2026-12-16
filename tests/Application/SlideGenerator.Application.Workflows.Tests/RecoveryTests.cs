/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows.Tests
 * File: RecoveryTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Domain.Workflows.Control;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;
using Xunit;

namespace SlideGenerator.Application.Workflows.Tests;

/// <summary>Tests of resuming recovered and paused workflows: what the jobs see and which of them run again.</summary>
public sealed class RecoveryTests
{
	private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	private static async Task<(Rig Rig, WorkflowId Id)> SeedAsync(string state, Action<TestWorkflow> build)
	{
		var rig = new Rig(build: build);
		var id = WorkflowId.New();
		await rig.Store.AddAsync(
			new WorkflowRecord(id, "test", "seeded", "{}", WorkflowStatus.Running, DateTimeOffset.UtcNow, null),
			[new JobRecord(id, 0, "test.job", JobStatus.Running, state, DateTimeOffset.UtcNow)]);
		await rig.Runtime.RecoverAsync(Ct);
		return (rig, id);
	}

	/// <summary>A recovered job already holds its persisted state when its work starts again.</summary>
	[Fact]
	public async Task Resume_RecoveredJob_SeesPersistedStateInRunAsync()
	{
		var seen = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
		var (rig, id) = await SeedAsync(new JsonCodec().Write(new Counter(7)), workflow =>
			workflow.Put(new TestJob("job", (self, _, _) =>
			{
				seen.TrySetResult(self.State.Value);
				return Task.CompletedTask;
			})));
		var workflow = rig.Runtime.Find(id)!;

		await workflow.ResumeAsync();
		await workflow.WaitIdleAsync().WaitAsync(Limit, Ct);

		(await seen.Task.WaitAsync(Limit, Ct)).Should().Be(7);
	}

	/// <summary>A job stored without any state recovers with the default state and runs.</summary>
	[Fact]
	public async Task Resume_RecoveredJobWithoutState_RunsWithDefaultState()
	{
		TestJob? job = null;
		var (rig, id) = await SeedAsync("", workflow => job = workflow.Put(new TestJob("job")));
		var workflow = rig.Runtime.Find(id)!;

		await workflow.ResumeAsync();
		await workflow.WaitIdleAsync().WaitAsync(Limit, Ct);

		job!.State.Should().Be(default(Counter));
		job.Runs.Should().Equal(true);
		workflow.Status.Should().Be(WorkflowStatus.Complete);
	}

	/// <summary>A job that already completed is not run again when its workflow is resumed.</summary>
	[Fact]
	public async Task Resume_AfterPause_DoesNotRerunCompleteJob()
	{
		var workflow = new TestWorkflow("rerun");
		var done = workflow.Put(new TestJob("done"));
		var later = workflow.Put(new TestJob("later", Bodies.BlockThenFinish()), [done]);
		await new Rig().Runtime.StartAsync(workflow);
		await later.Started.Task.WaitAsync(Limit, Ct);
		await workflow.PauseAsync();

		await workflow.ResumeAsync();
		await workflow.WaitIdleAsync().WaitAsync(Limit, Ct);

		done.Runs.Should().HaveCount(1);
		later.Runs.Should().Equal(false, true);
		workflow.Status.Should().Be(WorkflowStatus.Complete);
	}

	/// <summary>A workflow stored as finished never keeps a live job: pending, running and paused ones become cancelled.</summary>
	[Fact]
	public async Task Recover_FinishedWorkflowWithLiveJobs_CancelsThoseJobs()
	{
		TestWorkflow? built = null;
		var rig = new Rig(build: wf =>
		{
			built = wf;
			wf.Put(new TestJob("running"));
			wf.Put(new TestJob("pending"));
			wf.Put(new TestJob("done"));
		});
		var id = WorkflowId.New();
		await rig.Store.AddAsync(
			new WorkflowRecord(id, "test", "seeded", "{}", WorkflowStatus.Cancelled, DateTimeOffset.UtcNow,
				DateTimeOffset.UtcNow),
			[
				new JobRecord(id, 0, "test.job", JobStatus.Running, "", DateTimeOffset.UtcNow),
				new JobRecord(id, 1, "test.job", JobStatus.Pending, "", DateTimeOffset.UtcNow),
				new JobRecord(id, 2, "test.job", JobStatus.Complete, "", DateTimeOffset.UtcNow)
			]);

		await rig.Runtime.RecoverAsync(Ct);

		built!.Status.Should().Be(WorkflowStatus.Cancelled);
		built.Jobs.Select(job => job.Status).Should()
			.Equal(JobStatus.Cancelled, JobStatus.Cancelled, JobStatus.Complete);
		rig.Store.Job(id, 0)!.Status.Should().Be(JobStatus.Cancelled);
		rig.Store.Job(id, 1)!.Status.Should().Be(JobStatus.Cancelled);
	}

	/// <summary>A workflow whose jobs all ended before a crash is completed on recovery, its clean-up included.</summary>
	[Fact]
	public async Task Recover_AllJobsEnded_CompletesAndCleansUp()
	{
		TestWorkflow? built = null;
		var rig = new Rig(build: wf =>
		{
			built = wf;
			wf.Put(new TestJob("complete"));
		});
		var id = WorkflowId.New();
		await rig.Store.AddAsync(
			new WorkflowRecord(id, "test", "seeded", "{}", WorkflowStatus.Running, DateTimeOffset.UtcNow, null),
			[new JobRecord(id, 0, "test.job", JobStatus.Complete, "", DateTimeOffset.UtcNow)]);

		await rig.Runtime.RecoverAsync(Ct);

		(built!.Status, built.FinishedCalls).Should().Be((WorkflowStatus.Complete, 1));
	}

	/// <summary>A failed workflow comes back failed, with its failed job ready to be resumed from its state.</summary>
	[Fact]
	public async Task Recover_FailedWorkflow_CanBeResumed()
	{
		TestWorkflow? built = null;
		var rig = new Rig(build: wf =>
		{
			built = wf;
			wf.Put(new TestJob("complete"));
			wf.Put(new TestJob("failed"));
		});
		var id = WorkflowId.New();
		await rig.Store.AddAsync(
			new WorkflowRecord(id, "test", "seeded", "{}", WorkflowStatus.Failed, DateTimeOffset.UtcNow, null),
			[
				new JobRecord(id, 0, "test.job", JobStatus.Complete, "", DateTimeOffset.UtcNow),
				new JobRecord(id, 1, "test.job", JobStatus.Failed, "", DateTimeOffset.UtcNow)
			]);

		await rig.Runtime.RecoverAsync(Ct);

		built!.Status.Should().Be(WorkflowStatus.Failed);
		(await rig.Runtime.DeleteFinishedAsync()).Should().Be(0, "it can still be resumed");
		(await built.ResumeAsync()).Should().Be(ControlOutcome.Done);
		await built.WaitIdleAsync();
		built.Status.Should().Be(WorkflowStatus.Complete);
	}

	/// <summary>A stop that a crash interrupted (stored as cancelled, with jobs still open) is finished on recovery.</summary>
	[Fact]
	public async Task Recover_InterruptedStop_FinishesTheStop()
	{
		TestWorkflow? built = null;
		TestJob? started = null;
		var rig = new Rig(build: wf =>
		{
			built = wf;
			wf.Put(new TestJob("cancelled"));
			started = wf.Put(new TestJob("paused"));
			wf.Put(new TestJob("pending"));
		});
		var id = WorkflowId.New();
		await rig.Store.AddAsync(
			new WorkflowRecord(id, "test", "seeded", "{}", WorkflowStatus.Cancelled, DateTimeOffset.UtcNow, null),
			[
				new JobRecord(id, 0, "test.job", JobStatus.Cancelled, "", DateTimeOffset.UtcNow),
				new JobRecord(id, 1, "test.job", JobStatus.Running, "", DateTimeOffset.UtcNow),
				new JobRecord(id, 2, "test.job", JobStatus.Pending, "", DateTimeOffset.UtcNow)
			]);

		await rig.Runtime.RecoverAsync(Ct);

		built!.Status.Should().Be(WorkflowStatus.Cancelled);
		built.FinishedCalls.Should().Be(1);
		built.Jobs.Select(job => job.Status).Should().OnlyContain(status => status == JobStatus.Cancelled);
		started!.Discarded.Should().BeTrue();
		rig.Store.Workflow(id)!.Status.Should().Be(WorkflowStatus.Cancelled);
		rig.Store.Job(id, 2)!.Status.Should().Be(JobStatus.Cancelled);
	}
}