/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows.Tests
 * File: RunnerControlTests.cs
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
using SlideGenerator.Domain.Workflows.Control;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;
using Xunit;
using Job = SlideGenerator.Application.Workflows.Services.Job;
using Workflow = SlideGenerator.Application.Workflows.Services.Workflow;

namespace SlideGenerator.Application.Workflows.Tests;

/// <summary>Tests of the control requests (pause, resume, stop) of the runner and of what they discard.</summary>
public sealed class RunnerControlTests
{
	private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	private static TaskCompletionSource NewGate()
	{
		return new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
	}

	private static async Task<(TestWorkflow Workflow, TestJob Job)> StartBlockedAsync(Rig rig)
	{
		var workflow = new TestWorkflow("blocked");
		var job = workflow.Put(new TestJob("job", (self, _, ct) => self.BlockAsync(ct)));
		await rig.Runtime.StartAsync(workflow);
		await job.Started.Task.WaitAsync(Limit, Ct);
		return (workflow, job);
	}

	/// <summary>A workflow that is already paused cannot be paused again.</summary>
	[Fact]
	public async Task Pause_AlreadyPaused_NotAllowed()
	{
		var (workflow, _) = await StartBlockedAsync(new Rig());
		await workflow.PauseAsync();

		var result = await workflow.PauseAsync();

		result.Should().Be(ControlOutcome.NotAllowed);
		workflow.Status.Should().Be(WorkflowStatus.Paused);
	}

	/// <summary>A running workflow cannot be resumed.</summary>
	[Fact]
	public async Task Resume_RunningWorkflow_NotAllowed()
	{
		var (workflow, _) = await StartBlockedAsync(new Rig());

		var result = await workflow.ResumeAsync();

		result.Should().Be(ControlOutcome.NotAllowed);
		workflow.Status.Should().Be(WorkflowStatus.Running);
	}

	/// <summary>A workflow that never started is stopped: its jobs are cancelled and nothing was run to discard.</summary>
	[Fact]
	public async Task Stop_NeverStartedWorkflow_CancelsJobsWithoutDiscard()
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("never-started");
		var job = workflow.Put(new TestJob("job"));
		var runner = new WorkflowRunner(workflow, rig.Context);
		await runner.AddToStoreAsync();

		var result = await runner.StopAsync();

		result.Should().Be(ControlOutcome.Done);
		workflow.Status.Should().Be(WorkflowStatus.Cancelled);
		job.Status.Should().Be(JobStatus.Cancelled);
		job.Runs.Should().BeEmpty();
		job.Discarded.Should().BeFalse();
		workflow.FinishedCalls.Should().Be(1);
	}

	/// <summary>Of two pause requests made while the run is still unwinding, exactly one is done.</summary>
	[Fact]
	public async Task Pause_TwiceWhileUnwinding_OnlyOneDone()
	{
		var unwind = NewGate();
		var workflow = new TestWorkflow("double-pause");
		var job = workflow.Put(new TestJob("job", Bodies.BlockUntil(unwind)));
		await new Rig().Runtime.StartAsync(workflow);
		await job.Started.Task.WaitAsync(Limit, Ct);

		var first = workflow.PauseAsync();
		var second = workflow.PauseAsync();
		unwind.SetResult();
		var results = await Task.WhenAll(first, second).WaitAsync(Limit, Ct);

		results.Should().BeEquivalentTo([ControlOutcome.Done, ControlOutcome.NotAllowed]);
		workflow.Status.Should().Be(WorkflowStatus.Paused);
	}

	/// <summary>Of two stop requests made while the run is still unwinding, exactly one is done.</summary>
	[Fact]
	public async Task Stop_TwiceWhileUnwinding_OnlyOneDone()
	{
		var unwind = NewGate();
		var workflow = new TestWorkflow("double-stop");
		var job = workflow.Put(new TestJob("job", Bodies.BlockUntil(unwind)));
		await new Rig().Runtime.StartAsync(workflow);
		await job.Started.Task.WaitAsync(Limit, Ct);

		var first = workflow.StopAsync();
		var second = workflow.StopAsync();
		unwind.SetResult();
		var results = await Task.WhenAll(first, second).WaitAsync(Limit, Ct);

		results.Should().BeEquivalentTo([ControlOutcome.Done, ControlOutcome.NotAllowed]);
		workflow.Status.Should().Be(WorkflowStatus.Cancelled);
	}

	/// <summary>A stop that arrives while a pause is unwinding wins: the workflow ends Cancelled and the job is discarded.</summary>
	[Fact]
	public async Task Stop_WhilePauseUnwinds_EndsCancelledAndDiscards()
	{
		var unwind = NewGate();
		var workflow = new TestWorkflow("pause-then-stop");
		var job = workflow.Put(new TestJob("job", Bodies.BlockUntil(unwind)));
		await new Rig().Runtime.StartAsync(workflow);
		await job.Started.Task.WaitAsync(Limit, Ct);

		var pause = workflow.PauseAsync();
		var stop = workflow.StopAsync();
		unwind.SetResult();
		await Task.WhenAll(pause, stop).WaitAsync(Limit, Ct);

		workflow.Status.Should().Be(WorkflowStatus.Cancelled);
		job.Status.Should().Be(JobStatus.Cancelled);
		job.Discarded.Should().BeTrue();
	}

	/// <summary>A pause keeps the partial work: the interrupted job is not discarded.</summary>
	[Fact]
	public async Task Pause_RunningJob_DoesNotDiscard()
	{
		var (workflow, job) = await StartBlockedAsync(new Rig());

		await workflow.PauseAsync();

		job.Discarded.Should().BeFalse();
	}

	/// <summary>A stop discards the job that was running but never one that already completed.</summary>
	[Fact]
	public async Task Stop_CompleteJob_IsNotDiscarded()
	{
		var workflow = new TestWorkflow("stop-after-complete");
		var done = workflow.Put(new TestJob("done"));
		var blocked = workflow.Put(new TestJob("blocked", (self, _, ct) => self.BlockAsync(ct)), [done]);
		await new Rig().Runtime.StartAsync(workflow);
		await blocked.Started.Task.WaitAsync(Limit, Ct);

		await workflow.StopAsync();

		done.Status.Should().Be(JobStatus.Complete);
		done.Discarded.Should().BeFalse();
		blocked.Discarded.Should().BeTrue();
	}

	/// <summary>Pausing the parent pauses the child's running job and the job that holds the child.</summary>
	[Fact]
	public async Task Pause_ParentWithChild_PausesChild()
	{
		var child = new TestWorkflow("child");
		var inner = child.Put(new TestJob("inner", (self, _, ct) => self.BlockAsync(ct)));
		var parent = new TestWorkflow("parent");
		var nested = parent.Nest(child);
		await new Rig().Runtime.StartAsync(parent);
		await inner.Started.Task.WaitAsync(Limit, Ct);

		await parent.PauseAsync();

		parent.Status.Should().Be(WorkflowStatus.Paused);
		nested.Status.Should().Be(JobStatus.Paused);
		inner.Status.Should().Be(JobStatus.Paused);
		inner.Discarded.Should().BeFalse();
	}

	/// <summary>Stopping the parent cancels the child's job, discards its partial work and cancels the parent's job.</summary>
	[Fact]
	public async Task Stop_ParentWithChild_CancelsChild()
	{
		var child = new TestWorkflow("child");
		var inner = child.Put(new TestJob("inner", (self, _, ct) => self.BlockAsync(ct)));
		var parent = new TestWorkflow("parent");
		var nested = parent.Nest(child);
		await new Rig().Runtime.StartAsync(parent);
		await inner.Started.Task.WaitAsync(Limit, Ct);

		await parent.StopAsync();

		parent.Status.Should().Be(WorkflowStatus.Cancelled);
		nested.Status.Should().Be(JobStatus.Cancelled);
		inner.Status.Should().Be(JobStatus.Cancelled);
		inner.Discarded.Should().BeTrue();
	}

	/// <summary>A resume issued while an idle stop is running is refused, so the stop ends the workflow Cancelled.</summary>
	[Fact]
	public async Task Resume_WhileIdleStopRuns_NotAllowedAndStopWins()
	{
		var rig = new Rig();
		var (workflow, job) = await StartBlockedAsync(rig);
		await workflow.PauseAsync();
		var entered = NewGate();
		var release = NewGate();
		rig.Store.BeforeSaveNow = async _ =>
		{
			entered.TrySetResult();
			await release.Task;
		};
		var stop = workflow.StopAsync();
		await entered.Task.WaitAsync(Limit, Ct);

		var resume = await workflow.ResumeAsync();
		release.SetResult();
		var stopped = await stop.WaitAsync(Limit, Ct);

		resume.Should().Be(ControlOutcome.NotAllowed);
		stopped.Should().Be(ControlOutcome.Done);
		workflow.Status.Should().Be(WorkflowStatus.Cancelled);
		job.Runs.Should().HaveCount(1);
		job.Status.Should().Be(JobStatus.Cancelled);
	}

	/// <summary>A pause that arrives after the last job finished reports that nothing was paused.</summary>
	[Fact]
	public async Task Pause_WhileLastRunEnds_NotAllowedAndWorkflowCompletes()
	{
		var rig = new Rig();
		var workflow = new GatedEndWorkflow();
		workflow.Put(new TestJob("job"));
		await rig.Runtime.StartAsync(workflow);
		await workflow.Ending.Task.WaitAsync(Limit, Ct);

		var pause = workflow.PauseAsync();
		workflow.Release.SetResult();
		var result = await pause.WaitAsync(Limit, Ct);
		await workflow.WaitIdleAsync().WaitAsync(Limit, Ct);

		result.Should().Be(ControlOutcome.NotAllowed);
		workflow.Status.Should().Be(WorkflowStatus.Complete);
	}

	/// <summary>A workflow whose run holds in its end hook, after the graph is done and the outcome is decided.</summary>
	private sealed class GatedEndWorkflow() : Workflow(WorkflowId.New(), "gated-end", "test", new object())
	{
		/// <summary>Completes when the end hook is reached.</summary>
		public TaskCompletionSource Ending { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

		/// <summary>Lets the end hook return.</summary>
		public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

		/// <summary>Adds a job.</summary>
		public TJob Put<TJob>(TJob job) where TJob : Job
		{
			return Add(job);
		}

		/// <inheritdoc />
		public override async ValueTask OnRunEndedAsync()
		{
			Ending.TrySetResult();
			await Release.Task.ConfigureAwait(false);
		}
	}

	#region One job

	private static TestJob Failing(string name, Func<bool> fails)
	{
		return new TestJob(name, (_, _, _) => fails() ? throw new IOException("in use") : Task.CompletedTask);
	}

	private static TestJob Blocking(string name)
	{
		return new TestJob(name, (self, _, ct) => self.BlockAsync(ct));
	}

	private static async Task WaitForAsync(Func<bool> condition)
	{
		var deadline = DateTime.UtcNow + Limit;
		while (!condition() && DateTime.UtcNow < deadline) await Task.Delay(5, Ct);
		condition().Should().BeTrue();
	}

	/// <summary>
	///     A failed job leaves the others alone; the workflow is failed once they ended, and resuming it runs only the
	///     failed job again, as a recovery, and then the job that waited for it.
	/// </summary>
	[Fact]
	public async Task Resume_AfterJobFailed_RetriesOnlyThatJob()
	{
		var rig = new Rig();
		var locked = true;
		var workflow = new TestWorkflow("retry");
		var failed = workflow.Put(Failing("failed", () => locked));
		var other = workflow.Put(new TestJob("other"));
		var dependent = workflow.Put(new TestJob("dependent"), [failed]);
		await rig.Runtime.StartAsync(workflow);
		await WaitForAsync(() => workflow.Status == WorkflowStatus.Failed);

		(failed.Status, other.Status, dependent.Status).Should()
			.Be((JobStatus.Failed, JobStatus.Complete, JobStatus.Pending));
		workflow.ToView().Jobs[0].Error.Should().Be("in use");
		workflow.FinishedCalls.Should().Be(0, "it can still be resumed");

		locked = false;
		(await workflow.ResumeAsync()).Should().Be(ControlOutcome.Done);
		await WaitForAsync(() => workflow.Status == WorkflowStatus.Complete);

		failed.Runs.Should().Equal(false, true);
		other.Runs.Should().Equal(false);
		dependent.Status.Should().Be(JobStatus.Complete);
		workflow.ToView().Jobs[0].Error.Should().BeNull();
		workflow.FinishedCalls.Should().Be(1);
	}

	/// <summary>A failed job is tried again while another job runs, without disturbing that one.</summary>
	[Fact]
	public async Task ResumeJob_WhileAnotherRuns_RetriesItAtOnce()
	{
		var rig = new Rig();
		var locked = true;
		var workflow = new TestWorkflow("retry");
		var failed = workflow.Put(Failing("failed", () => locked));
		var other = workflow.Put(Blocking("other"));
		await rig.Runtime.StartAsync(workflow);
		await other.Started.Task.WaitAsync(Limit, Ct);
		await WaitForAsync(() => failed.Status == JobStatus.Failed);
		workflow.Status.Should().Be(WorkflowStatus.Running);

		locked = false;
		(await workflow.ResumeJobAsync(0)).Should().Be(ControlOutcome.Done);

		await WaitForAsync(() => failed.Status == JobStatus.Complete);
		(other.Status, workflow.Status).Should().Be((JobStatus.Running, WorkflowStatus.Running));
		other.Runs.Should().Equal(false);
		await workflow.StopAsync();
	}

	/// <summary>Pausing one job leaves the other running, and resuming it continues only that job.</summary>
	[Fact]
	public async Task PauseJob_OneOfTwo_OnlyThatOnePauses()
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("pause");
		var first = workflow.Put(Blocking("first"));
		var second = workflow.Put(Blocking("second"));
		await rig.Runtime.StartAsync(workflow);
		await Task.WhenAll(first.Started.Task, second.Started.Task).WaitAsync(Limit, Ct);

		(await workflow.PauseJobAsync(0)).Should().Be(ControlOutcome.Done);
		(await workflow.PauseJobAsync(0)).Should().Be(ControlOutcome.NotAllowed);

		(first.Status, second.Status, workflow.Status).Should()
			.Be((JobStatus.Paused, JobStatus.Running, WorkflowStatus.Running));
		first.Discarded.Should().BeFalse();

		(await workflow.ResumeJobAsync(0)).Should().Be(ControlOutcome.Done);
		await WaitForAsync(() => first.Status == JobStatus.Running);
		first.Runs.Should().Equal(false, true);
		second.Runs.Should().Equal(false);
		await workflow.StopAsync();
	}

	/// <summary>Resuming one job of a paused workflow leaves the others paused; the workflow pauses again after it.</summary>
	[Fact]
	public async Task ResumeJob_PausedWorkflow_RunsOnlyThatJob()
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("pause");
		var blocked = true;
		var first = workflow.Put(new TestJob("first", (self, _, ct) => blocked ? self.BlockAsync(ct) : Task.CompletedTask));
		var second = workflow.Put(Blocking("second"));
		await rig.Runtime.StartAsync(workflow);
		await Task.WhenAll(first.Started.Task, second.Started.Task).WaitAsync(Limit, Ct);
		await workflow.PauseAsync();
		blocked = false;

		(await workflow.ResumeJobAsync(0)).Should().Be(ControlOutcome.Done);

		await WaitForAsync(() => workflow.Status == WorkflowStatus.Paused && first.Status == JobStatus.Complete);
		second.Status.Should().Be(JobStatus.Paused);
		second.Runs.Should().Equal(false);
	}

	/// <summary>Stopping one job discards its work, skips what depends on it and leaves the other running.</summary>
	[Fact]
	public async Task StopJob_Running_DiscardsItAndSkipsItsDependents()
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("stop");
		var first = workflow.Put(Blocking("first"));
		var second = workflow.Put(Blocking("second"));
		var dependent = workflow.Put(new TestJob("dependent"), [first]);
		await rig.Runtime.StartAsync(workflow);
		await Task.WhenAll(first.Started.Task, second.Started.Task).WaitAsync(Limit, Ct);

		(await workflow.StopJobAsync(0)).Should().Be(ControlOutcome.Done);

		(first.Status, first.Discarded).Should().Be((JobStatus.Cancelled, true));
		await WaitForAsync(() => dependent.Status == JobStatus.Skipped);
		(second.Status, workflow.Status).Should().Be((JobStatus.Running, WorkflowStatus.Running));
		(await workflow.ResumeJobAsync(0)).Should().Be(ControlOutcome.NotAllowed);
		await workflow.StopAsync();
	}

	/// <summary>Giving up the only failed job ends the workflow: complete when another job completed.</summary>
	[Theory]
	[InlineData(true, WorkflowStatus.Complete)]
	[InlineData(false, WorkflowStatus.Cancelled)]
	public async Task StopJob_LastFailedOne_EndsTheWorkflow(bool anotherCompleted, WorkflowStatus expected)
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("give up");
		var failed = workflow.Put(Failing("failed", () => true));
		if (anotherCompleted) workflow.Put(new TestJob("other"));
		await rig.Runtime.StartAsync(workflow);
		await WaitForAsync(() => workflow.Status == WorkflowStatus.Failed);

		(await workflow.StopJobAsync(0)).Should().Be(ControlOutcome.Done);

		(workflow.Status, failed.Status, failed.Discarded).Should().Be((expected, JobStatus.Cancelled, true));
		(await rig.Store.LoadAllAsync()).Single().Workflow.Status.Should().Be(expected);
		workflow.FinishedCalls.Should().Be(1);
		rig.Events.All.OfType<WorkflowStatusChanged>().Select(e => e.Status).Should()
			.Equal(WorkflowStatus.Running, WorkflowStatus.Failed, expected);
	}

	/// <summary>A job that does not exist is reported as such.</summary>
	[Fact]
	public async Task ControlJob_UnknownIndex_NotFound()
	{
		var (workflow, _) = await StartBlockedAsync(new Rig());

		(await workflow.PauseJobAsync(7)).Should().Be(ControlOutcome.NotFound);
		(await workflow.ResumeJobAsync(-1)).Should().Be(ControlOutcome.NotFound);
		(await workflow.StopJobAsync(7)).Should().Be(ControlOutcome.NotFound);
		await workflow.StopAsync();
	}

	/// <summary>
	///     Any mix of concurrent requests on the same jobs leaves the workflow at rest in a status that its jobs agree
	///     with, never stuck.
	/// </summary>
	[Fact]
	public async Task Control_ManyAtOnce_NeverHangs()
	{
		for (var round = 0; round < 200; round++)
		{
			var rig = new Rig();
			var workflow = new TestWorkflow("storm");
			for (var i = 0; i < 3; i++)
				workflow.Put(new TestJob("job", async (_, _, ct) => await Task.Delay(1, ct)));
			await rig.Runtime.StartAsync(workflow);
			var random = new Random(round);
			var requests = Enumerable.Range(0, 12).Select(_ => (Action: random.Next(5), Job: random.Next(3))).ToList();

			await Task.WhenAll(requests.Select(request => Task.Run<Task>(() => request.Action switch
			{
				0 => workflow.PauseAsync(),
				1 => workflow.ResumeAsync(),
				2 => workflow.PauseJobAsync(request.Job),
				3 => workflow.ResumeJobAsync(request.Job),
				_ => workflow.StopJobAsync(request.Job)
			}).Unwrap())).WaitAsync(Limit, Ct);
			await workflow.WaitIdleAsync().WaitAsync(Limit, Ct);

			workflow.Status.Should().Be(workflow.Outcome);
			await workflow.StopAsync().WaitAsync(Limit, Ct);
			workflow.IsFinished.Should().BeTrue();
			(await rig.Store.LoadAllAsync()).Single().Workflow.Status.Should().Be(workflow.Status);
		}
	}

	#endregion
}
