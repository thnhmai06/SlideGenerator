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
using SlideFiller.Domain.Workflows.Control;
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
		harness.Settings.MaxConcurrentWorksheets = 1;
		harness.PauseAfter(1);
		var workflow = await harness.StartAsync([harness.BuildSpec(), harness.BuildSpec()], "pause");
		var first = workflow.Worksheets[0];
		var second = workflow.Worksheets[1];

		await harness.IdleAsync();

		workflow.Status.Should().Be(Status.Paused);
		first.Status.Should().Be(Status.Paused);
		(second.Status, second.State.Saved).Should()
			.Be((Status.Paused, 0), "a queued job must not start while the workflow is paused");

		var parkedAt = first.State.Saved;
		var eventCount = harness.Events.All.Count;
		await Task.Delay(600, Ct);
		first.State.Saved.Should().Be(parkedAt);
		harness.Events.All.Count.Should().Be(eventCount, "nothing happens while paused");

		harness.Runtime.Resume([workflow.Name]).Should().Equal(Outcome.Accepted);
		await WorkflowTestHarness.WaitForStatusAsync(workflow, Status.Complete, TestTimeout, Ct);

		workflow.Jobs.Should().OnlyContain(job => job.Status == Status.Complete);
		workflow.Worksheets.Should().OnlyContain(job => job.State.Saved == 18);
	}

	/// <summary>
	///     Stopping a paused workflow ends it Cancelled: the job that had started and the one that never did are
	///     both Cancelled, and the finished slides stay.
	/// </summary>
	[Fact(DisplayName = "INTEGRATION: (b) stop while paused cancels every job")]
	public async Task StopWhilePaused_CancelsEveryJobAndKeepsTheSlides()
	{
		await using var harness = new WorkflowTestHarness();
		harness.Settings.MaxConcurrentWorksheets = 1;
		harness.PauseAfter(1);
		var workflow = await harness.StartAsync([harness.BuildSpec(), harness.BuildSpec()], "stop");
		var firstOutput = workflow.Worksheets[0].Plan.PresentationPath;

		await harness.IdleAsync();

		harness.Runtime.Stop([workflow.Name]).Should().Equal(Outcome.Accepted);
		await harness.IdleAsync();

		workflow.Status.Should().Be(Status.Cancelled);
		workflow.Jobs.Should().OnlyContain(job => job.Status == Status.Cancelled);
		(await harness.TextsOfAsync(firstOutput, Ct)).Should().ContainSingle();
		File.Exists(workflow.Worksheets[1].Plan.PresentationPath).Should().BeFalse("it never made a slide");
		Directory.Exists(Path.Combine(harness.TempRoot, "working", "stop")).Should().BeFalse();
		await harness.Store.FlushAsync();
		(await harness.Store.LoadAllAsync()).Single().Jobs.Should().OnlyContain(job => job.Status == Status.Cancelled);
	}

	/// <summary>Deleting a running workflow stops it, waits for it to unwind, then removes its rows.</summary>
	[Fact(DisplayName = "INTEGRATION: (b) delete stops, waits and removes the rows")]
	public async Task Delete_RunningWorkflow_StopsItAndRemovesItsRows()
	{
		await using var harness = new WorkflowTestHarness();
		var workflow = await harness.StartAsync([harness.BuildSpec()], "delete");
		await WorkflowTestHarness.WaitUntilAsync(() => workflow.Worksheets[0].Status == Status.Running, TestTimeout,
			"the job is running", Ct);

		(await harness.Runtime.DeleteAsync([workflow.Name])).Should().Equal(Outcome.Accepted);
		await harness.IdleAsync();

		harness.Find(workflow.Name).Should().BeNull();
		(await harness.Store.LoadAllAsync()).Should().BeEmpty();
		(await harness.Runtime.DeleteAsync([workflow.Name])).Should().Equal([Outcome.NotFound],
			"it is no longer in the runtime");
	}
}