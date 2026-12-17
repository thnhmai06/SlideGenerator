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
using SlideGenerator.Application.Generation.Messages;
using SlideGenerator.Application.Generation.Services;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Application.Workflows.Messages;
using SlideGenerator.Domain.Generation.Jobs;
using SlideGenerator.Domain.Generation.Recipes;
using SlideGenerator.Domain.Generation.Rows;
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
		var open = () => File.OpenRead(outputPath).Dispose();
		open.Should().Throw<IOException>("nobody may open the old result while the job runs");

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

	/// <summary>
	///     A result that another program has open fails only its own job, before any work; once the file is closed,
	///     resuming that job replaces it.
	/// </summary>
	[Fact]
	public async Task Job_PreviousResultIsOpen_FailsAloneAndCanBeResumed()
	{
		if (!WorkflowTestHarness.HasLicense())
			Assert.Skip("SYNCFUSION_LICENSE_KEY not set: add the secret to run this integration test");

		await using var harness = new WorkflowTestHarness();
		var outputPath = Path.Combine(harness.TempRoot, "result.pptx");
		await File.WriteAllBytesAsync(outputPath, PreviousResult, Ct);
		var range = new IndexRangeFilter(1, 2);

		GenerationWorkflow workflow;
		await using (File.Open(outputPath, FileMode.Open, FileAccess.Read, FileShare.None))
		{
			workflow = await harness.StartAsync([
				harness.BuildSpec(rowRange: range, outputPath: outputPath), harness.BuildSpec(rowRange: range)
			]);
			await workflow.WaitIdleAsync().WaitAsync(TestTimeout, Ct);
		}

		workflow.Slides.Select(job => job.Status).Should().Equal(JobStatus.Failed, JobStatus.Complete);
		workflow.Status.Should().Be(WorkflowStatus.Failed);
		workflow.ToView().Jobs[0].Error.Should().Contain("result.pptx");
		(await File.ReadAllBytesAsync(outputPath, Ct)).Should().Equal(PreviousResult);
		File.Exists(PartialOf(outputPath)).Should().BeFalse("the file is checked before any work");

		(await workflow.ResumeJobAsync(0)).Should().Be(ControlOutcome.Done);
		await workflow.WaitIdleAsync().WaitAsync(TestTimeout, Ct);

		workflow.Status.Should().Be(WorkflowStatus.Complete, harness.ReadLog(workflow.Id));
		using var output = await harness.OpenPresentationReadOnlyAsync(outputPath, Ct);
		output.SlideCount.Should().Be(2);
	}

	/// <summary>
	///     Pausing saves the rows done since the last save, and the resumed job ends with the same slides as one that
	///     was never paused.
	/// </summary>
	[Fact]
	public async Task Job_PausedBetweenSaves_LosesNoRowAndEndsWithTheSameSlides()
	{
		if (!WorkflowTestHarness.HasLicense())
			Assert.Skip("SYNCFUSION_LICENSE_KEY not set: add the secret to run this integration test");

		await using var harness = new WorkflowTestHarness();
		var outputPath = Path.Combine(harness.TempRoot, "result.pptx");
		var uninterrupted = harness.BuildSpec();
		// The job waits in its fourth row, so a slow machine cannot let it reach the save at ten rows first.
		using var hold = new ManualResetEventSlim();
		harness.Events.Holding = e => e is JobProgressed { Job: 0, Current: 4 } ? hold : null;
		var workflow = await harness.StartAsync([harness.BuildSpec(outputPath: outputPath), uninterrupted]);
		await WorkflowTestHarness.WaitUntilAsync(() => harness.Events.All.OfType<RowProgressed>()
			.Count(row => row is { Job: 0, Status: RowStatus.Done }) >= 3, TestTimeout, "three rows are done", Ct);

		var pause = workflow.PauseJobAsync(0);
		hold.Set();
		(await pause).Should().Be(ControlOutcome.Done);

		await harness.Store.FlushAsync();
		var persisted = harness.Codec.Read<SlideJobState>(
			(await harness.Store.LoadAllAsync()).Single().Jobs.Single(job => job.Index == 0).State);
		persisted.CurrentRow.Should().BeInRange(3, 9, "they were not saved by the cadence of ten rows yet");
		using (var partial = await harness.OpenPresentationReadOnlyAsync(PartialOf(outputPath), Ct))
		{
			partial.SlideCount.Should().Be(persisted.CurrentRow);
		}

		(await workflow.ResumeJobAsync(0)).Should().Be(ControlOutcome.Done);
		await workflow.WaitIdleAsync().WaitAsync(TestTimeout, Ct);

		workflow.Status.Should().Be(WorkflowStatus.Complete, harness.ReadLog(workflow.Id));
		var resumed = await harness.TextsOfAsync(outputPath, Ct);
		resumed.Should().HaveCount(18).And.OnlyHaveUniqueItems("every row has its own link");
		resumed.Should().Equal(await harness.TextsOfAsync(uninterrupted.OutputPath, Ct));
	}

	/// <summary>A job with no row to generate completes without touching the previous result.</summary>
	[Fact]
	public async Task Job_NoRowSelected_CompletesAndKeepsThePreviousResult()
	{
		if (!WorkflowTestHarness.HasLicense())
			Assert.Skip("SYNCFUSION_LICENSE_KEY not set: add the secret to run this integration test");

		await using var harness = new WorkflowTestHarness();
		var outputPath = Path.Combine(harness.TempRoot, "result.pptx");
		await File.WriteAllBytesAsync(outputPath, PreviousResult, Ct);
		var workflow = await harness.StartAsync([
			harness.BuildSpec(rowRange: new IndexRangeFilter(900, 901), outputPath: outputPath)
		]);
		await workflow.WaitIdleAsync().WaitAsync(TestTimeout, Ct);

		workflow.Status.Should().Be(WorkflowStatus.Complete, harness.ReadLog(workflow.Id));
		(await File.ReadAllBytesAsync(outputPath, Ct)).Should().Equal(PreviousResult);
		File.Exists(PartialOf(outputPath)).Should().BeFalse();
		harness.ReadLog(workflow.Id).Should().Contain("no file is written");
	}
}
