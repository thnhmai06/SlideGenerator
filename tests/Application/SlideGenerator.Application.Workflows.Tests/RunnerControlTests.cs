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
using SlideGenerator.Application.Workflows.Models;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Domain.Workflows.Control;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;
using Xunit;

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
}
