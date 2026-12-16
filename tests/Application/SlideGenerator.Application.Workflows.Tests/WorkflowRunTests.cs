/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows.Tests
 * File: WorkflowRunTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Collections.Concurrent;
using FluentAssertions;
using SlideGenerator.Application.Workflows.Models;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Domain.Workflows.Control;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;
using Xunit;

namespace SlideGenerator.Application.Workflows.Tests;

/// <summary>Tests of how a <c>Workflow</c> schedules, runs, pauses, resumes and stops its jobs.</summary>
public sealed class WorkflowRunTests
{
	private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	private static Func<TestJob, JobRun, CancellationToken, Task> Records(ConcurrentQueue<string> trace)
	{
		return (job, _, _) =>
		{
			trace.Enqueue(job.Name);
			return Task.CompletedTask;
		};
	}

	/// <summary>A job that starts after another runs only once that one has completed.</summary>
	[Fact]
	public async Task Run_JobAfterDependency_RunsInDependencyOrder()
	{
		var trace = new ConcurrentQueue<string>();
		var workflow = new TestWorkflow("order");
		var a = workflow.Put(new TestJob("a", Records(trace)));
		var b = workflow.Put(new TestJob("b", Records(trace)), [a]);
		workflow.Put(new TestJob("c", Records(trace)), [b]);

		await new Rig().RunAsync(workflow);

		trace.Should().Equal("a", "b", "c");
		workflow.Status.Should().Be(WorkflowStatus.Complete);
	}

	/// <summary>A job whose condition is false is skipped, and so is whatever depends on it.</summary>
	[Fact]
	public async Task Run_WhenFalse_SkipsJobAndItsDependents()
	{
		var workflow = new TestWorkflow("when");
		var first = workflow.Put(new TestJob("first"));
		var gated = workflow.Put(new TestJob("gated"), [first], () => false);
		var after = workflow.Put(new TestJob("after"), [gated]);

		await new Rig().RunAsync(workflow);

		workflow.Jobs.Select(job => job.Status).Should()
			.Equal(JobStatus.Complete, JobStatus.Skipped, JobStatus.Skipped);
		after.Runs.Should().BeEmpty();
		workflow.Status.Should().Be(WorkflowStatus.Complete);
	}

	/// <summary>A failed job leaves its dependents waiting, its siblings complete and the workflow ends Failed.</summary>
	[Fact]
	public async Task Run_JobThrows_DependentsWaitAndSiblingsComplete()
	{
		var workflow = new TestWorkflow("failure");
		var bad = workflow.Put(new TestJob("bad", (_, _, _) => throw new InvalidOperationException("boom")));
		workflow.Put(new TestJob("dependent"), [bad]);
		workflow.Put(new TestJob("sibling"));

		await new Rig().RunAsync(workflow);

		workflow.Jobs.Select(job => job.Status).Should()
			.Equal(JobStatus.Failed, JobStatus.Pending, JobStatus.Complete);
		workflow.Status.Should().Be(WorkflowStatus.Failed);
		workflow.Finished.Should().BeNull();
	}

	/// <summary>Every status the workflow and its jobs go through is written to the store.</summary>
	[Fact]
	public async Task Run_Completes_PersistsFinalStatuses()
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("persist");
		workflow.Put(new TestJob("only", (job, _, _) => job.Save(3, true)));

		await rig.RunAsync(workflow);

		rig.Store.Workflow(workflow.Id)!.Status.Should().Be(WorkflowStatus.Complete);
		rig.Store.Workflow(workflow.Id)!.Finished.Should().NotBeNull();
		rig.Store.Job(workflow.Id, 0)!.Status.Should().Be(JobStatus.Complete);
		rig.Store.Job(workflow.Id, 0)!.State.Should().Contain("3");
	}

	/// <summary>Pausing interrupts the running job, marks it Paused and unwinds the run.</summary>
	[Fact]
	public async Task Pause_RunningJob_UnwindsAndMarksPaused()
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("pause");
		var job = workflow.Put(new TestJob("job", (self, _, ct) => self.BlockAsync(ct)));
		var next = workflow.Put(new TestJob("next"), [job]);
		await rig.Runtime.StartAsync(workflow);
		await job.Started.Task.WaitAsync(Limit, Ct);

		var result = await workflow.PauseAsync();

		result.Should().Be(ControlOutcome.Done);
		workflow.Status.Should().Be(WorkflowStatus.Paused);
		job.Status.Should().Be(JobStatus.Paused);
		next.Status.Should().Be(JobStatus.Pending);
		rig.Store.Workflow(workflow.Id)!.Status.Should().Be(WorkflowStatus.Paused);
		rig.Store.Job(workflow.Id, 0)!.Status.Should().Be(JobStatus.Paused);
	}

	/// <summary>A resumed job restarts from the state it saved and knows it is recovering.</summary>
	[Fact]
	public async Task Resume_PausedJob_RestartsFromSavedStateAsRecovery()
	{
		var seen = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
		var workflow = new TestWorkflow("resume");
		var job = workflow.Put(new TestJob("job", async (self, run, ct) =>
		{
			if (run.IsRecovery)
			{
				seen.SetResult(self.State.Value);
				return;
			}

			await self.Save(5);
			await self.BlockAsync(ct);
		}));
		var rig = new Rig();
		await rig.Runtime.StartAsync(workflow);
		await job.Started.Task.WaitAsync(Limit, Ct);
		await workflow.PauseAsync();

		var result = await workflow.ResumeAsync();
		await workflow.WaitIdleAsync().WaitAsync(Limit, Ct);

		result.Should().Be(ControlOutcome.Done);
		(await seen.Task.WaitAsync(Limit, Ct)).Should().Be(5);
		job.Runs.Should().Equal(false, true);
		workflow.Status.Should().Be(WorkflowStatus.Complete);
	}

	/// <summary>Stopping a running workflow cancels its job, discards the partial work and runs the finish hook.</summary>
	[Fact]
	public async Task Stop_RunningJob_CancelsAndDiscards()
	{
		var rig = new Rig();
		var workflow = new TestWorkflow("stop");
		var job = workflow.Put(new TestJob("job", (self, _, ct) => self.BlockAsync(ct)));
		var next = workflow.Put(new TestJob("next"), [job]);
		await rig.Runtime.StartAsync(workflow);
		await job.Started.Task.WaitAsync(Limit, Ct);

		var result = await workflow.StopAsync();

		result.Should().Be(ControlOutcome.Done);
		workflow.Status.Should().Be(WorkflowStatus.Cancelled);
		job.Status.Should().Be(JobStatus.Cancelled);
		job.Discarded.Should().BeTrue();
		next.Status.Should().Be(JobStatus.Cancelled);
		next.Discarded.Should().BeFalse("it never started");
		workflow.FinishedCalls.Should().Be(1);
		rig.Store.Workflow(workflow.Id)!.Status.Should().Be(WorkflowStatus.Cancelled);
	}

	/// <summary>Stopping a paused workflow still cancels and discards the job it interrupted.</summary>
	[Fact]
	public async Task Stop_PausedWorkflow_CancelsAndDiscards()
	{
		var workflow = new TestWorkflow("stop-paused");
		var job = workflow.Put(new TestJob("job", (self, _, ct) => self.BlockAsync(ct)));
		await new Rig().Runtime.StartAsync(workflow);
		await job.Started.Task.WaitAsync(Limit, Ct);
		await workflow.PauseAsync();

		var result = await workflow.StopAsync();

		result.Should().Be(ControlOutcome.Done);
		workflow.Status.Should().Be(WorkflowStatus.Cancelled);
		job.Status.Should().Be(JobStatus.Cancelled);
		job.Discarded.Should().BeTrue();
		workflow.FinishedCalls.Should().Be(1);
	}

	/// <summary>Control requests on a finished workflow are refused.</summary>
	[Fact]
	public async Task Control_AfterCompletion_NotAllowed()
	{
		var workflow = new TestWorkflow("done");
		workflow.Put(new TestJob("job"));
		await new Rig().RunAsync(workflow);

		(await workflow.PauseAsync()).Should().Be(ControlOutcome.NotAllowed);
		(await workflow.ResumeAsync()).Should().Be(ControlOutcome.NotAllowed);
		(await workflow.StopAsync()).Should().Be(ControlOutcome.NotAllowed);
	}

	/// <summary>With a limit of one, many jobs never run at the same time.</summary>
	[Fact]
	public async Task Run_GateLimitOne_RunsOneJobAtATime()
	{
		var current = 0;
		var peak = 0;
		var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var workflow = new TestWorkflow("limit-one");
		var jobs = Enumerable.Range(0, 5).Select(i => workflow.Put(new TestJob($"j{i}", async (self, _, _) =>
		{
			var now = Interlocked.Increment(ref current);
			InterlockedMax(ref peak, now);
			self.Started.TrySetResult();
			await release.Task;
			Interlocked.Decrement(ref current);
		}))).ToList();
		await new Rig(1).Runtime.StartAsync(workflow);
		await Task.WhenAny(jobs.Select(job => job.Started.Task)).WaitAsync(Limit, Ct);

		release.SetResult();
		await workflow.WaitIdleAsync().WaitAsync(Limit, Ct);

		peak.Should().Be(1);
		workflow.Status.Should().Be(WorkflowStatus.Complete);
	}

	/// <summary>With a limit of two, two jobs run together and the others wait for a slot.</summary>
	[Fact]
	public async Task Run_GateLimitTwo_RunsTwoJobsTogether()
	{
		var current = 0;
		var peak = 0;
		var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var workflow = new TestWorkflow("limit-two");
		var jobs = Enumerable.Range(0, 4).Select(i => workflow.Put(new TestJob($"j{i}", async (self, _, _) =>
		{
			InterlockedMax(ref peak, Interlocked.Increment(ref current));
			self.Started.TrySetResult();
			await release.Task;
			Interlocked.Decrement(ref current);
		}))).ToList();
		await new Rig(2).Runtime.StartAsync(workflow);
		await Task.WhenAll(jobs.Take(2).Select(job => job.Started.Task)).WaitAsync(Limit, Ct);

		release.SetResult();
		await workflow.WaitIdleAsync().WaitAsync(Limit, Ct);

		peak.Should().Be(2);
	}

	/// <summary>A child workflow runs as one job; its dependents wait for it, even when the gate has one slot.</summary>
	[Fact]
	public async Task Run_SubWorkflow_RunsChildJobsBeforeDependents()
	{
		var trace = new ConcurrentQueue<string>();
		var child = new TestWorkflow("child");
		var inner = child.Put(new TestJob("inner-1", Records(trace)));
		child.Put(new TestJob("inner-2", Records(trace)), [inner]);
		var workflow = new TestWorkflow("parent");
		var nested = workflow.Nest(child);
		workflow.Put(new TestJob("outer", Records(trace)), [nested]);

		await new Rig(1).RunAsync(workflow);

		trace.Should().Equal("inner-1", "inner-2", "outer");
		workflow.Status.Should().Be(WorkflowStatus.Complete);
		child.Jobs.Select(job => job.Status).Should().OnlyContain(status => status == JobStatus.Complete);
	}

	/// <summary>A failed job of a child workflow fails the child's job in the parent.</summary>
	[Fact]
	public async Task Run_SubWorkflowJobFails_FailsParentJob()
	{
		var child = new TestWorkflow("child");
		child.Put(new TestJob("bad", (_, _, _) => throw new InvalidOperationException("boom")));
		var workflow = new TestWorkflow("parent");
		var nested = workflow.Nest(child);

		await new Rig().RunAsync(workflow);

		nested.Status.Should().Be(JobStatus.Failed);
		workflow.Status.Should().Be(WorkflowStatus.Failed);
	}

	/// <summary>A store write that throws inside a job fails that job and the workflow instead of hanging it.</summary>
	[Fact]
	public async Task Run_StoreWriteThrows_FailsJobWithoutHanging()
	{
		var rig = new Rig();
		rig.Store.FailSaveNow = record => record.State.Contains("13");
		var workflow = new TestWorkflow("store");
		var bad = workflow.Put(new TestJob("bad", (job, _, _) => job.Save(13, true)));
		var good = workflow.Put(new TestJob("good"));

		await rig.RunAsync(workflow);

		bad.Status.Should().Be(JobStatus.Failed);
		good.Status.Should().Be(JobStatus.Complete);
		workflow.Status.Should().Be(WorkflowStatus.Failed);
	}

	private static void InterlockedMax(ref int target, int value)
	{
		int seen;
		while (value > (seen = Volatile.Read(ref target)))
			if (Interlocked.CompareExchange(ref target, value, seen) == seen)
				return;
	}
}