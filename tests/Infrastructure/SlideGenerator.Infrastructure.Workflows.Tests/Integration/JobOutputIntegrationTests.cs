/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Workflows.Tests
 * File: JobOutputIntegrationTests.cs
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
using SlideGenerator.Domain.Generation.Recipes;
using SlideGenerator.Domain.Workflows.Control;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;
using Xunit;

namespace SlideGenerator.Infrastructure.Workflows.Tests.Integration;

/// <summary>
///     A job writes into its working (<c>.partial</c>) file and only replaces the final result once every row has
///     been generated: an existing result survives a cancelled run, and a completed run swaps the new presentation
///     in and leaves no working file behind.
/// </summary>
public sealed class JobOutputIntegrationTests
{
	private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(60);

	private static readonly byte[] PreviousResult = [1, 2, 3, 4, 5];

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	private static string PartialOf(string outputPath)
	{
		return Path.ChangeExtension(outputPath, ".partial.pptx");
	}

	/// <summary>A completed job replaces an existing result and removes its working file.</summary>
	[Fact]
	public async Task Job_Completes_ReplacesAnExistingResultAndLeavesNoWorkingFile()
	{
		if (!WorkflowTestHarness.HasLicense())
			Assert.Skip("SYNCFUSION_LICENSE_KEY not set: add the secret to run this integration test");

		await using var harness = new WorkflowTestHarness();
		var outputPath = Path.Combine(harness.TempRoot, "result.pptx");
		await File.WriteAllBytesAsync(outputPath, PreviousResult, Ct);

		var workflow = await harness.StartAsync([
			harness.BuildSpec(rowRange: new IndexRangeFilter(1, 3), outputPath: outputPath)
		]);
		await workflow.WaitIdleAsync().WaitAsync(TestTimeout, Ct);

		workflow.Status.Should().Be(WorkflowStatus.Complete, harness.ReadLog(workflow.Id));
		(await File.ReadAllBytesAsync(outputPath, Ct)).Should().NotEqual(PreviousResult);
		using var output = await harness.OpenPresentationReadOnlyAsync(outputPath, Ct);
		output.SlideCount.Should().Be(3);
		File.Exists(PartialOf(outputPath)).Should().BeFalse();
	}

	/// <summary>
	///     Stopping a job mid-run keeps the previous result untouched, discards the working file and ends the job
	///     Cancelled.
	/// </summary>
	[Fact]
	public async Task Job_IsStoppedMidway_KeepsThePreviousResultAndRemovesTheWorkingFile()
	{
		if (!WorkflowTestHarness.HasLicense())
			Assert.Skip("SYNCFUSION_LICENSE_KEY not set: add the secret to run this integration test");

		await using var harness = new WorkflowTestHarness();
		var outputPath = Path.Combine(harness.TempRoot, "result.pptx");
		await File.WriteAllBytesAsync(outputPath, PreviousResult, Ct);

		var workflow = await harness.StartAsync([harness.BuildSpec(outputPath: outputPath)]);
		await WorkflowTestHarness.WaitUntilAsync(() => File.Exists(PartialOf(outputPath)), TestTimeout,
			"the working file exists", Ct);
		(await File.ReadAllBytesAsync(outputPath, Ct)).Should()
			.Equal(PreviousResult, "the old result stays during the run");

		(await workflow.StopAsync()).Should().Be(ControlOutcome.Done);

		workflow.Slides[0].Status.Should().Be(JobStatus.Cancelled);
		(await File.ReadAllBytesAsync(outputPath, Ct)).Should().Equal(PreviousResult);
		File.Exists(PartialOf(outputPath)).Should().BeFalse();
	}

	/// <summary>
	///     The saved row never exceeds the slides held by the working file ("the DB is never ahead of the file"):
	///     after pausing at the first periodic save, the persisted row is at most the file's slide count.
	/// </summary>
	[Fact]
	public async Task Job_PersistedRowNeverExceedsTheSlidesSavedInTheWorkingFile()
	{
		if (!WorkflowTestHarness.HasLicense())
			Assert.Skip("SYNCFUSION_LICENSE_KEY not set: add the secret to run this integration test");

		await using var harness = new WorkflowTestHarness();
		var outputPath = Path.Combine(harness.TempRoot, "result.pptx");
		var workflow = await harness.StartAsync([harness.BuildSpec(outputPath: outputPath)]);
		await WorkflowTestHarness.WaitUntilAsync(() => workflow.Slides[0].State.CurrentRow >= 1, TestTimeout,
			"the job saved a row", Ct);

		(await workflow.PauseAsync()).Should().Be(ControlOutcome.Done);
		await harness.Store.FlushAsync();

		var persisted = harness.Codec.Read<SlideJobState>(
			(await harness.Store.LoadAllAsync()).Single().Jobs.Single().State);
		persisted.CurrentRow.Should().BeGreaterThanOrEqualTo(1);
		using var partial = await harness.OpenPresentationReadOnlyAsync(PartialOf(outputPath), Ct);
		partial.SlideCount.Should().BeGreaterThanOrEqualTo(persisted.CurrentRow,
			"the database must never be ahead of the working file");
	}
}