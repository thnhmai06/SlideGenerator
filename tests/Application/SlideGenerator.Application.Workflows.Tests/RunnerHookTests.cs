/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows.Tests
 * File: RunnerHookTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Domain.Workflows.Workflows;
using Xunit;

namespace SlideGenerator.Application.Workflows.Tests;

/// <summary>Tests of when the runner calls the workflow hooks.</summary>
public sealed class RunnerHookTests
{
	private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	private static async Task RunAsync(HookedWorkflow workflow)
	{
		await new Rig().Runtime.StartAsync(workflow);
		await workflow.WaitIdleAsync().WaitAsync(Limit, Ct);
	}

	private static async Task<(HookedWorkflow Workflow, TestJob Job)> StartBlockedAsync()
	{
		var workflow = new HookedWorkflow();
		var job = workflow.Put(new TestJob("job", Bodies.BlockThenFinish()));
		await new Rig().Runtime.StartAsync(workflow);
		await job.Started.Task.WaitAsync(Limit, Ct);
		return (workflow, job);
	}

	/// <summary>The starting hook runs once for the first run and once more for each resume.</summary>
	[Fact]
	public async Task OnRunStarting_StartThenResume_RunsOncePerRun()
	{
		var (workflow, _) = await StartBlockedAsync();
		workflow.Starting.Should().Be(1);
		await workflow.PauseAsync();

		await workflow.ResumeAsync();
		await workflow.WaitIdleAsync().WaitAsync(Limit, Ct);

		workflow.Starting.Should().Be(2);
	}

	/// <summary>The run-ended hook runs when a run ends by a pause.</summary>
	[Fact]
	public async Task OnRunEnded_AfterPause_Runs()
	{
		var (workflow, _) = await StartBlockedAsync();

		await workflow.PauseAsync();

		workflow.Ended.Should().Be(1);
	}

	/// <summary>The run-ended hook runs when a run ends by completing.</summary>
	[Fact]
	public async Task OnRunEnded_AfterCompletion_Runs()
	{
		var workflow = new HookedWorkflow();
		workflow.Put(new TestJob("job"));

		await RunAsync(workflow);

		workflow.Ended.Should().Be(1);
	}

	/// <summary>The run-ended hook runs even when a job threw.</summary>
	[Fact]
	public async Task OnRunEnded_AfterJobThrows_Runs()
	{
		var workflow = new HookedWorkflow();
		workflow.Put(new TestJob("job", (_, _, _) => throw new InvalidOperationException("boom")));

		await RunAsync(workflow);

		workflow.Ended.Should().Be(1);
	}

	/// <summary>The finish hook runs exactly once when the workflow completes.</summary>
	[Fact]
	public async Task OnFinished_Complete_RunsOnce()
	{
		var workflow = new HookedWorkflow();
		workflow.Put(new TestJob("job"));

		await RunAsync(workflow);

		(workflow.Status, workflow.Finishes).Should().Be((WorkflowStatus.Complete, 1));
	}

	/// <summary>The finish hook does not run when the workflow fails, because it can still be resumed.</summary>
	[Fact]
	public async Task OnFinished_Failed_DoesNotRun()
	{
		var workflow = new HookedWorkflow();
		workflow.Put(new TestJob("job", (_, _, _) => throw new InvalidOperationException("boom")));

		await RunAsync(workflow);

		(workflow.Status, workflow.Finishes).Should().Be((WorkflowStatus.Failed, 0));
	}

	/// <summary>The finish hook runs exactly once when the workflow is stopped.</summary>
	[Fact]
	public async Task OnFinished_Cancelled_RunsOnce()
	{
		var (workflow, _) = await StartBlockedAsync();

		await workflow.StopAsync();

		(workflow.Status, workflow.Finishes).Should().Be((WorkflowStatus.Cancelled, 1));
	}

	/// <summary>A pause is not the end of the workflow: the finish hook does not run.</summary>
	[Fact]
	public async Task OnFinished_Pause_DoesNotRun()
	{
		var (workflow, _) = await StartBlockedAsync();

		await workflow.PauseAsync();

		workflow.Finishes.Should().Be(0);
	}
}