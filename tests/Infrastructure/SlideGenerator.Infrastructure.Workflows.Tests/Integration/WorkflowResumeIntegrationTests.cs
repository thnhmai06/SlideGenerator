/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Workflows.Tests
 * File: WorkflowResumeIntegrationTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideGenerator.Application.Generation.Services;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Domain.Generation.Jobs;
using SlideGenerator.Domain.Workflows.Control;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;
using Xunit;

namespace SlideGenerator.Infrastructure.Workflows.Tests.Integration;

/// <summary>
///     Crash recovery. A workflow is run part-way, its rows are rewritten to Running (what a killed process
///     leaves behind), and a brand-new runtime over the same SQLite file recovers it as Paused; resuming continues
///     from the persisted state, completes, and keeps appending to the same <c>.log</c> file.
/// </summary>
public sealed class WorkflowResumeIntegrationTests
{
	private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(90);

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	/// <summary>The recovered workflow is Paused, nothing runs until resumed, and then it finishes from its saved row.</summary>
	[Fact(DisplayName = "INTEGRATION: (d) crash then recover then resume continues from the saved row")]
	public async Task CrashThenRecover_IsPaused_ThenResumeContinuesFromSavedRow()
	{
		if (!WorkflowTestHarness.HasLicense())
			Assert.Skip("SYNCFUSION_LICENSE_KEY not set: add the secret to run this integration test");

		await using var first = new WorkflowTestHarness();
		var workflow = await first.StartAsync([first.BuildSpec()], "crash");
		var outputPath = workflow.Slides[0].Output.OutputPath;
		await WorkflowTestHarness.WaitUntilAsync(() => workflow.Slides[0].State.CurrentRow >= 1, TestTimeout,
			"the job saved a row", Ct);

		// The process dies mid-run: nothing but what reached the database survives.
		await first.Runtime.ShutdownAsync();
		await first.ForceRunningRowsAsync(Ct);
		var persistedRow = Persisted(await first.Store.LoadAllAsync(), first).CurrentRow;
		persistedRow.Should().BeGreaterThanOrEqualTo(1);
		var linesBefore = first.ReadLog(workflow.Id).Split('\n').Length;

		await using var second = WorkflowTestHarness.OpenRecoveredOn(first);
		await second.Runtime.RecoverAsync(Ct);

		var recovered = second.Runtime.Find(workflow.Id).Should().BeOfType<GenerationWorkflow>().Subject;
		recovered.Status.Should().Be(WorkflowStatus.Paused, "recovery never runs anything by itself");
		recovered.Slides[0].Status.Should().Be(JobStatus.Paused);
		recovered.Slides[0].State.CurrentRow.Should().Be(persistedRow);
		File.Exists(outputPath).Should().BeFalse();

		(await recovered.ResumeAsync()).Should().Be(ControlOutcome.Done);
		// Idle comes after the final status is stored; the status in memory changes just before that.
		await recovered.WaitIdleAsync().WaitAsync(TestTimeout, Ct);

		recovered.Status.Should().Be(WorkflowStatus.Complete, second.ReadLog(workflow.Id));
		recovered.Slides[0].Status.Should().Be(JobStatus.Complete);
		recovered.Slides[0].State.Phase.Should().Be(GenerationPhase.Done);
		File.Exists(outputPath).Should().BeTrue();
		File.Exists(Path.ChangeExtension(outputPath, ".partial.pptx")).Should().BeFalse();
		second.ReadLog(workflow.Id).Split('\n').Length.Should().BeGreaterThan(linesBefore,
			"the recovered run appends to the same log file");
		(await second.Store.LoadAllAsync()).Single().Workflow.Status.Should().Be(WorkflowStatus.Complete);
	}

	private static SlideJobState Persisted(
		IReadOnlyList<(WorkflowRecord Workflow, IReadOnlyList<JobRecord> Jobs)> all, WorkflowTestHarness harness)
	{
		return harness.Codec.Read<SlideJobState>(all.Single().Jobs.Single().State);
	}
}