/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows.Tests
 * File: RuntimeTests.cs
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

/// <summary>Tests of the <c>Runtime</c>: recovery, shutdown, deletion and events.</summary>
public sealed class RuntimeTests
{
	private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	private static async Task<(Rig Rig, TestJob Job, WorkflowId Id)> SeedAsync(
		WorkflowStatus workflow, JobStatus job, string? kind = null)
	{
		TestJob? created = null;
		var rig = new Rig(build: wf => created = wf.Put(new TestJob("job")));
		var id = WorkflowId.New();
		var record = new WorkflowRecord(id, kind ?? "test", "seeded", "{}", workflow, DateTimeOffset.UtcNow, null);
		await rig.Store.AddAsync(record, [
			new JobRecord(id, 0, "test.job", job, new JsonCodec().Write(new Counter(7)), DateTimeOffset.UtcNow)
		]);
		await rig.Runtime.RecoverAsync(Ct);
		return (rig, created!, id);
	}

	/// <summary>A workflow that was running when the process died comes back Paused and does not run.</summary>
	[Fact]
	public async Task Recover_RunningWorkflow_BecomesPausedWithoutRunning()
	{
		var (rig, job, id) = await SeedAsync(WorkflowStatus.Running, JobStatus.Running);

		var workflow = rig.Runtime.Find(id)!;

		workflow.Status.Should().Be(WorkflowStatus.Paused);
		job.Status.Should().Be(JobStatus.Paused);
		job.State.Should().Be(new Counter(7));
		job.Runs.Should().BeEmpty();
		rig.Store.Workflow(id)!.Status.Should().Be(WorkflowStatus.Paused);
		rig.Store.Job(id, 0)!.Status.Should().Be(JobStatus.Paused);
	}

	/// <summary>A workflow the store cannot persist is not left behind in the runtime.</summary>
	[Fact]
	public async Task Start_StoreFails_Throws_AndLeavesNothingLive()
	{
		var rig = new Rig();
		rig.Store.FailAdd = true;
		var workflow = new TestWorkflow("doomed");
		workflow.Put(new TestJob("job"));

		var start = () => rig.Runtime.StartAsync(workflow);

		await start.Should().ThrowAsync<IOException>();
		rig.Runtime.All.Should().BeEmpty();
	}

	/// <summary>A pending workflow is recovered as Paused too.</summary>
	[Fact]
	public async Task Recover_PendingWorkflow_BecomesPaused()
	{
		var (rig, job, id) = await SeedAsync(WorkflowStatus.Pending, JobStatus.Pending);

		rig.Runtime.Find(id)!.Status.Should().Be(WorkflowStatus.Paused);
		job.Status.Should().Be(JobStatus.Pending);
	}

	/// <summary>A finished workflow is loaded with its final statuses untouched.</summary>
	[Fact]
	public async Task Recover_FinishedWorkflow_KeepsItsStatuses()
	{
		var (rig, job, id) = await SeedAsync(WorkflowStatus.Complete, JobStatus.Complete);

		rig.Runtime.Find(id)!.Status.Should().Be(WorkflowStatus.Complete);
		job.Status.Should().Be(JobStatus.Complete);
		job.Runs.Should().BeEmpty();
	}

	/// <summary>A stored workflow of a kind nobody registered is ignored.</summary>
	[Fact]
	public async Task Recover_UnknownKind_IsSkipped()
	{
		var (rig, _, id) = await SeedAsync(WorkflowStatus.Running, JobStatus.Running, "other");

		rig.Runtime.Find(id).Should().BeNull();
		rig.Runtime.All.Should().BeEmpty();
	}

	/// <summary>Resuming a recovered workflow runs its job as a recovery with the stored state.</summary>
	[Fact]
	public async Task Resume_RecoveredWorkflow_RunsJobAsRecovery()
	{
		var (rig, job, id) = await SeedAsync(WorkflowStatus.Running, JobStatus.Running);
		var workflow = rig.Runtime.Find(id)!;

		await workflow.ResumeAsync();
		await workflow.WaitIdleAsync().WaitAsync(Limit, Ct);

		job.Runs.Should().Equal(true);
		workflow.Status.Should().Be(WorkflowStatus.Complete);
	}

	/// <summary>Shutdown pauses running workflows instead of cancelling them, then flushes the store.</summary>
	[Fact]
	public async Task Shutdown_RunningWorkflow_PausesAndFlushes()
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("shutdown");
		var job = workflow.Put(new TestJob("job", (self, _, ct) => self.BlockAsync(ct)));
		await rig.Runtime.StartAsync(workflow);
		await job.Started.Task.WaitAsync(Limit, Ct);

		await rig.Runtime.ShutdownAsync();

		workflow.Status.Should().Be(WorkflowStatus.Paused);
		job.Status.Should().Be(JobStatus.Paused);
		job.Discarded.Should().BeFalse();
		rig.Store.Workflow(workflow.Id)!.Status.Should().Be(WorkflowStatus.Paused);
		rig.Store.Flushes.Should().BeGreaterThan(0);
	}

	/// <summary>Deleting a running workflow stops it, waits for it to unwind and removes it everywhere.</summary>
	[Fact]
	public async Task Delete_RunningWorkflow_StopsAndRemovesIt()
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("delete");
		var job = workflow.Put(new TestJob("job", (self, _, ct) => self.BlockAsync(ct)));
		await rig.Runtime.StartAsync(workflow);
		await job.Started.Task.WaitAsync(Limit, Ct);

		var deleted = await rig.Runtime.DeleteAsync(workflow.Id);

		deleted.Should().BeTrue();
		job.Discarded.Should().BeTrue();
		rig.Runtime.Find(workflow.Id).Should().BeNull();
		rig.Store.Workflow(workflow.Id).Should().BeNull();
		rig.Events.All.OfType<WorkflowDeleted>().Should().ContainSingle(e => e.Id == workflow.Id);
	}

	/// <summary>Deleting an unknown id reports false.</summary>
	[Fact]
	public async Task Delete_UnknownId_ReturnsFalse()
	{
		(await new Rig().Runtime.DeleteAsync(WorkflowId.New())).Should().BeFalse();
	}

	/// <summary>Starting a workflow publishes its addition, then its status and progress changes.</summary>
	[Fact]
	public async Task Start_Workflow_PublishesAddedAndStatusEvents()
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("events");
		workflow.Put(new TestJob("job", (self, _, _) => self.Save(1)));

		await rig.RunAsync(workflow);

		var events = rig.Events.All.ToList();
		events[0].Should().BeOfType<WorkflowAdded>();
		events.OfType<WorkflowStatusChanged>().Select(e => e.Status).Should()
			.Equal(WorkflowStatus.Running, WorkflowStatus.Complete);
		events.OfType<JobStatusChanged>().Select(e => e.Status).Should().Equal(JobStatus.Running, JobStatus.Complete);
		events.OfType<JobProgressed>().Should().ContainSingle();
	}

	/// <summary>Starting the same workflow twice is rejected.</summary>
	[Fact]
	public async Task Start_SameWorkflowTwice_Throws()
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("twice");
		await rig.RunAsync(workflow);

		var act = () => rig.Runtime.StartAsync(workflow);

		await act.Should().ThrowAsync<InvalidOperationException>();
	}

	/// <summary>Deleting a paused workflow removes it from the runtime and the store.</summary>
	[Fact]
	public async Task Delete_PausedWorkflow_RemovesIt()
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("delete-paused");
		var job = workflow.Put(new TestJob("job", (self, _, ct) => self.BlockAsync(ct)));
		await rig.Runtime.StartAsync(workflow);
		await job.Started.Task.WaitAsync(Limit, Ct);
		await workflow.PauseAsync();

		var deleted = await rig.Runtime.DeleteAsync(workflow.Id);

		deleted.Should().BeTrue();
		rig.Runtime.Find(workflow.Id).Should().BeNull();
		rig.Store.Workflow(workflow.Id).Should().BeNull();
	}

	/// <summary>Shutdown leaves a workflow that is already paused paused, and still flushes the store.</summary>
	[Fact]
	public async Task Shutdown_PausedWorkflow_StaysPaused()
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("shutdown-paused");
		var job = workflow.Put(new TestJob("job", (self, _, ct) => self.BlockAsync(ct)));
		await rig.Runtime.StartAsync(workflow);
		await job.Started.Task.WaitAsync(Limit, Ct);
		await workflow.PauseAsync();

		await rig.Runtime.ShutdownAsync();

		workflow.Status.Should().Be(WorkflowStatus.Paused);
		rig.Store.Flushes.Should().BeGreaterThan(0);
	}

	/// <summary>A workflow can be found and listed as soon as its start returns.</summary>
	[Fact]
	public async Task Start_Workflow_IsFoundAndListedAtOnce()
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("found");
		workflow.Put(new TestJob("job", (self, _, ct) => self.BlockAsync(ct)));

		await rig.Runtime.StartAsync(workflow);

		rig.Runtime.Find(workflow.Id).Should().BeSameAs(workflow);
		rig.Runtime.All.Should().ContainSingle().Which.Should().BeSameAs(workflow);
		await workflow.StopAsync();
	}

	/// <summary>A stored workflow that cannot be restored is skipped and does not stop the others from loading.</summary>
	[Fact]
	public async Task Recover_WorkflowThatCannotBeRestored_IsSkippedAndTheRestLoad()
	{
		var rig = new Rig(build: wf =>
		{
			if (wf.Name == "bad")
				throw new InvalidOperationException("The stored input cannot be read.");

			wf.Put(new TestJob("job"));
		});
		var bad = WorkflowId.New();
		var good = WorkflowId.New();
		await rig.Store.AddAsync(
			new WorkflowRecord(bad, "test", "bad", "{}", WorkflowStatus.Running, DateTimeOffset.UtcNow, null), []);
		await rig.Store.AddAsync(
			new WorkflowRecord(good, "test", "good", "{}", WorkflowStatus.Running, DateTimeOffset.UtcNow, null), []);

		await rig.Runtime.RecoverAsync(Ct);

		rig.Runtime.All.Should().ContainSingle().Which.Id.Should().Be(good);
		rig.Store.Workflow(bad).Should().NotBeNull();
	}

	/// <summary>Deleting a paused workflow whose stop is already running waits for that stop before it removes the rows.</summary>
	[Fact]
	public async Task Delete_WhileIdleStopRuns_WaitsForTheStop()
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("delete-stopping");
		var job = workflow.Put(new TestJob("job", (self, _, ct) => self.BlockAsync(ct)));
		await rig.Runtime.StartAsync(workflow);
		await job.Started.Task.WaitAsync(Limit, Ct);
		await workflow.PauseAsync();
		var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		rig.Store.BeforeSaveNow = async _ =>
		{
			entered.TrySetResult();
			await release.Task;
		};
		var stop = workflow.StopAsync();
		await entered.Task.WaitAsync(Limit, Ct);

		var delete = rig.Runtime.DeleteAsync(workflow.Id);
		await Task.WhenAny(delete, Task.Delay(200, Ct));
		release.SetResult();
		await Task.WhenAll(stop, delete).WaitAsync(Limit, Ct);

		var events = rig.Events.All.ToList();
		events.Skip(events.FindIndex(e => e is WorkflowDeleted) + 1).OfType<JobStatusChanged>().Should().BeEmpty();
		rig.Store.Workflow(workflow.Id).Should().BeNull();
		rig.Store.Job(workflow.Id, 0).Should().BeNull();
	}
}