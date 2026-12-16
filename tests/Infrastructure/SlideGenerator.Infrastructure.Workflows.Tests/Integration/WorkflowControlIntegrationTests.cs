/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Workflows.Tests
 * File: WorkflowControlIntegrationTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Domain.Generation.Jobs;
using SlideGenerator.Domain.Workflows.Control;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;
using Xunit;

namespace SlideGenerator.Infrastructure.Workflows.Tests.Integration;

/// <summary>
///     Pause, resume, stop and delete through the real runtime. Pausing cancels the run, so the in-flight job
///     stops and continues from its last saved state; a job still queued for a gate slot never starts while paused.
/// </summary>
public sealed class WorkflowControlIntegrationTests
{
	private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(60);

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	/// <summary>
	///     With a cap of 1 the second job queues behind the first. Pausing once the first has saved a row parks
	///     the workflow: no progress while paused, the queued job stays Pending, and resuming completes every job.
	/// </summary>
	[Fact(DisplayName = "INTEGRATION: (b) pause stops progress, resume completes")]
	public async Task Pause_HaltsProgress_ThenResumeCompletes()
	{
		if (!WorkflowTestHarness.HasLicense())
			Assert.Skip("SYNCFUSION_LICENSE_KEY not set: add the secret to run this integration test");

		await using var harness = new WorkflowTestHarness();
		harness.Settings.MaxConcurrentJobs = 1;
		var workflow = await harness.StartAsync([harness.BuildSpec(), harness.BuildSpec()], "pause");
		var first = workflow.Slides[0];
		var second = workflow.Slides[1];

		await WorkflowTestHarness.WaitUntilAsync(() => first.State.CurrentRow >= 1, TestTimeout,
			"the first job saved a row", Ct);
		(await workflow.PauseAsync()).Should().Be(ControlOutcome.Done);

		workflow.Status.Should().Be(WorkflowStatus.Paused);
		first.Status.Should().Be(JobStatus.Paused);
		(second.Status, second.State.CurrentRow).Should()
			.Be((JobStatus.Paused, 0), "a queued job must not start while the workflow is paused");

		var parkedAt = first.State;
		var eventCount = harness.Events.All.Count;
		await Task.Delay(600, Ct);
		first.State.Should().Be(parkedAt);
		harness.Events.All.Count.Should().Be(eventCount, "nothing happens while paused");

		(await workflow.ResumeAsync()).Should().Be(ControlOutcome.Done);
		await WorkflowTestHarness.WaitForStatusAsync(workflow, WorkflowStatus.Complete, TestTimeout, Ct);

		workflow.Jobs.Should().OnlyContain(job => job.Status == JobStatus.Complete);
		workflow.Slides.Should().OnlyContain(job => job.State.Phase == GenerationPhase.Done);
	}

	/// <summary>
	///     Stopping a paused workflow ends it Cancelled: the job that had started and the one that never did are
	///     both Cancelled, and the working file is gone.
	/// </summary>
	[Fact(DisplayName = "INTEGRATION: (b) stop while paused cancels every job")]
	public async Task StopWhilePaused_CancelsEveryJobAndRemovesTheWorkingFile()
	{
		if (!WorkflowTestHarness.HasLicense())
			Assert.Skip("SYNCFUSION_LICENSE_KEY not set: add the secret to run this integration test");

		await using var harness = new WorkflowTestHarness();
		harness.Settings.MaxConcurrentJobs = 1;
		var workflow = await harness.StartAsync([harness.BuildSpec(), harness.BuildSpec()], "stop");
		var firstOutput = workflow.Slides[0].Output.OutputPath;

		await WorkflowTestHarness.WaitUntilAsync(() => workflow.Slides[0].State.CurrentRow >= 1, TestTimeout,
			"the first job saved a row", Ct);
		(await workflow.PauseAsync()).Should().Be(ControlOutcome.Done);

		(await workflow.StopAsync()).Should().Be(ControlOutcome.Done);

		workflow.Status.Should().Be(WorkflowStatus.Cancelled);
		workflow.Jobs.Should().OnlyContain(job => job.Status == JobStatus.Cancelled);
		File.Exists(Path.ChangeExtension(firstOutput, ".partial.pptx")).Should().BeFalse();
		File.Exists(firstOutput).Should().BeFalse("a stopped job never commits its output");
		(await harness.Store.LoadAllAsync()).Single().Workflow.Status.Should().Be(WorkflowStatus.Cancelled);
	}

	/// <summary>Deleting a running workflow stops it, waits for it to unwind, then removes its rows.</summary>
	[Fact(DisplayName = "INTEGRATION: (b) delete stops, waits and removes the rows")]
	public async Task Delete_RunningWorkflow_StopsItAndRemovesItsRows()
	{
		if (!WorkflowTestHarness.HasLicense())
			Assert.Skip("SYNCFUSION_LICENSE_KEY not set: add the secret to run this integration test");

		await using var harness = new WorkflowTestHarness();
		var workflow = await harness.StartAsync([harness.BuildSpec()], "delete");
		await WorkflowTestHarness.WaitUntilAsync(() => workflow.Slides[0].Status == JobStatus.Running, TestTimeout,
			"the job is running", Ct);

		(await harness.Runtime.DeleteAsync(workflow.Id)).Should().BeTrue();

		harness.Runtime.Find(workflow.Id).Should().BeNull();
		(await harness.Store.LoadAllAsync()).Should().BeEmpty();
		(await harness.Runtime.DeleteAsync(workflow.Id)).Should().BeFalse("it is no longer in the runtime");
	}
}