/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows.Tests
 * File: WorkflowControlIntegrationTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideFiller.Application.Workflows.Services;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Domain.Workflows.Workflows;
using Xunit;

namespace SlideFiller.Infrastructure.Workflows.Tests.Integration;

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
		await using var harness = new WorkflowTestHarness();
		harness.Settings.MaxConcurrentJobs = 1;
		var workflow = await harness.StartAsync([harness.BuildSpec(), harness.BuildSpec()], "pause");
		var first = workflow.Slides[0];
		var second = workflow.Slides[1];

		await WorkflowTestHarness.WaitUntilAsync(() => first.State.CurrentRow >= 1, TestTimeout,
			"the first job saved a row", Ct);
		await harness.PauseAsync(workflow);

		workflow.Status.Should().Be(Status.Paused);
		first.Status.Should().Be(Status.Paused);
		(second.Status, second.State.CurrentRow).Should()
			.Be((Status.Paused, 0), "a queued job must not start while the workflow is paused");

		var parkedAt = first.State;
		var eventCount = harness.Events.All.Count;
		await Task.Delay(600, Ct);
		first.State.Should().Be(parkedAt);
		harness.Events.All.Count.Should().Be(eventCount, "nothing happens while paused");

		harness.Runtime.Resume([workflow.Id]).Should().Equal(Outcome.Accepted);
		await WorkflowTestHarness.WaitForStatusAsync(workflow, Status.Complete, TestTimeout, Ct);

		workflow.Jobs.Should().OnlyContain(job => job.Status == Status.Complete);
		workflow.Slides.Should().OnlyContain(job => job.State.Phase == GenerationPhase.Done);
	}

	/// <summary>
	///     Stopping a paused workflow ends it Cancelled: the job that had started and the one that never did are
	///     both Cancelled, and the working file is gone.
	/// </summary>
	[Fact(DisplayName = "INTEGRATION: (b) stop while paused cancels every job")]
	public async Task StopWhilePaused_CancelsEveryJobAndRemovesTheWorkingFile()
	{
		await using var harness = new WorkflowTestHarness();
		harness.Settings.MaxConcurrentJobs = 1;
		var workflow = await harness.StartAsync([harness.BuildSpec(), harness.BuildSpec()], "stop");
		var firstOutput = workflow.Slides[0].Output.OutputPath;

		await WorkflowTestHarness.WaitUntilAsync(() => workflow.Slides[0].State.CurrentRow >= 1, TestTimeout,
			"the first job saved a row", Ct);
		await harness.PauseAsync(workflow);

		harness.Runtime.Stop([workflow.Id]).Should().Equal(Outcome.Accepted);
		await harness.IdleAsync();

		workflow.Status.Should().Be(Status.Cancelled);
		workflow.Jobs.Should().OnlyContain(job => job.Status == Status.Cancelled);
		File.Exists(Path.ChangeExtension(firstOutput, ".partial.pptx")).Should().BeFalse();
		File.Exists(firstOutput).Should().BeFalse("a stopped job never commits its output");
		await harness.Store.FlushAsync();
		(await harness.Store.LoadAllAsync()).Single().Jobs.Should().OnlyContain(job => job.Status == Status.Cancelled);
	}

	/// <summary>Deleting a running workflow stops it, waits for it to unwind, then removes its rows.</summary>
	[Fact(DisplayName = "INTEGRATION: (b) delete stops, waits and removes the rows")]
	public async Task Delete_RunningWorkflow_StopsItAndRemovesItsRows()
	{
		await using var harness = new WorkflowTestHarness();
		var workflow = await harness.StartAsync([harness.BuildSpec()], "delete");
		await WorkflowTestHarness.WaitUntilAsync(() => workflow.Slides[0].Status == Status.Running, TestTimeout,
			"the job is running", Ct);

		(await harness.Runtime.DeleteAsync([workflow.Id])).Should().Equal(Outcome.Accepted);
		await harness.IdleAsync();

		harness.Find(workflow.Id).Should().BeNull();
		(await harness.Store.LoadAllAsync()).Should().BeEmpty();
		(await harness.Runtime.DeleteAsync([workflow.Id])).Should().Equal([Outcome.NotFound],
			"it is no longer in the runtime");
	}
}