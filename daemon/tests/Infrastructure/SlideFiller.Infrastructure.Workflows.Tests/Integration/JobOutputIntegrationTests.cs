/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows.Tests
 * File: JobOutputIntegrationTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideFiller.Application.Generation.Messages;
using SlideFiller.Application.Generation.Services;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Application.Workflows.Services;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Domain.Generation.Rows;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Domain.Workflows.Workflows;
using Xunit;

namespace SlideFiller.Infrastructure.Workflows.Tests.Integration;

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
		await using var harness = new WorkflowTestHarness();
		var outputPath = Path.Combine(harness.TempRoot, "result.pptx");
		await File.WriteAllBytesAsync(outputPath, PreviousResult, Ct);

		var workflow = await harness.StartAsync([
			harness.BuildSpec(rowRange: new IndexRangeFilter(1, 3), outputPath: outputPath)
		]);
		await harness.IdleAsync();

		workflow.Status.Should().Be(Status.Complete, harness.ReadLog(workflow.Id));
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
		await using var harness = new WorkflowTestHarness();
		var outputPath = Path.Combine(harness.TempRoot, "result.pptx");
		await File.WriteAllBytesAsync(outputPath, PreviousResult, Ct);

		var workflow = await harness.StartAsync([harness.BuildSpec(outputPath: outputPath)]);
		await WorkflowTestHarness.WaitUntilAsync(() => File.Exists(PartialOf(outputPath)), TestTimeout,
			"the working file exists", Ct);
		var open = () => File.OpenRead(outputPath).Dispose();
		open.Should().Throw<IOException>("nobody may open the old result while the job runs");

		harness.Runtime.Stop([workflow.Id]).Should().Equal(Outcome.Accepted);
		await harness.IdleAsync();

		workflow.Slides[0].Status.Should().Be(Status.Cancelled);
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
		await using var harness = new WorkflowTestHarness();
		var outputPath = Path.Combine(harness.TempRoot, "result.pptx");
		var workflow = await harness.StartAsync([harness.BuildSpec(outputPath: outputPath)]);
		await WorkflowTestHarness.WaitUntilAsync(() => workflow.Slides[0].State.CurrentRow >= 1, TestTimeout,
			"the job saved a row", Ct);

		await harness.PauseAsync(workflow);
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
			await harness.IdleAsync();
		}

		workflow.Slides.Select(job => job.Status).Should().Equal(Status.Failed, Status.Complete);
		workflow.Status.Should().Be(Status.Failed);
		harness.Runtime.List().Single().Jobs[0].Error!.Message.Should().Contain("result.pptx");
		(await File.ReadAllBytesAsync(outputPath, Ct)).Should().Equal(PreviousResult);
		File.Exists(PartialOf(outputPath)).Should().BeFalse("the file is checked before any work");

		harness.Runtime.ResumeJobs([new JobRef(workflow.Id, workflow.Jobs[0].Id)]).Should().Equal(Outcome.Accepted);
		await harness.IdleAsync();

		workflow.Status.Should().Be(Status.Complete, harness.ReadLog(workflow.Id));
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
		await using var harness = new WorkflowTestHarness();
		var outputPath = Path.Combine(harness.TempRoot, "result.pptx");
		var uninterrupted = harness.BuildSpec();
		// The job waits in its fourth row, so a slow machine cannot let it reach the save at ten rows first.
		using var hold = new ManualResetEventSlim();
		var spec = harness.BuildSpec(outputPath: outputPath);
		var rows = 0;
		harness.Events.Holding = e => e is RowProgressed { Status: RowStatus.Done } row && row.Job.Value == spec.JobId &&
		                              Interlocked.Increment(ref rows) == 4
			? hold
			: null;
		var workflow = await harness.StartAsync([spec, uninterrupted]);
		var job = new JobRef(workflow.Id, workflow.Jobs[0].Id);
		await WorkflowTestHarness.WaitUntilAsync(() => Volatile.Read(ref rows) == 4, TestTimeout, "four rows are done",
			Ct);

		var pause = harness.Runtime.PauseJobs([job]);
		hold.Set();
		pause.Should().Equal(Outcome.Accepted);
		await harness.IdleAsync();

		await harness.Store.FlushAsync();
		var persisted = harness.Codec.Read<SlideJobState>(
			(await harness.Store.LoadAllAsync()).Single().Jobs.Single(row => row.Id == job.Job).State);
		persisted.CurrentRow.Should().BeInRange(3, 9, "they were not saved by the cadence of ten rows yet");
		using (var partial = await harness.OpenPresentationReadOnlyAsync(PartialOf(outputPath), Ct))
		{
			partial.SlideCount.Should().Be(persisted.CurrentRow);
		}

		harness.Runtime.ResumeJobs([job]).Should().Equal(Outcome.Accepted);
		await harness.IdleAsync();

		workflow.Status.Should().Be(Status.Complete, harness.ReadLog(workflow.Id));
		var resumed = await harness.TextsOfAsync(outputPath, Ct);
		resumed.Should().HaveCount(18).And.OnlyHaveUniqueItems("every row has its own link");
		resumed.Should().Equal(await harness.TextsOfAsync(uninterrupted.OutputPath, Ct));
	}

	/// <summary>A job with no row to generate completes without touching the previous result.</summary>
	[Fact]
	public async Task Job_NoRowSelected_CompletesAndKeepsThePreviousResult()
	{
		await using var harness = new WorkflowTestHarness();
		var outputPath = Path.Combine(harness.TempRoot, "result.pptx");
		await File.WriteAllBytesAsync(outputPath, PreviousResult, Ct);
		var workflow = await harness.StartAsync([
			harness.BuildSpec(rowRange: new IndexRangeFilter(900, 901), outputPath: outputPath)
		]);
		await harness.IdleAsync();

		workflow.Status.Should().Be(Status.Complete, harness.ReadLog(workflow.Id));
		(await File.ReadAllBytesAsync(outputPath, Ct)).Should().Equal(PreviousResult);
		File.Exists(PartialOf(outputPath)).Should().BeFalse();
		harness.ReadLog(workflow.Id).Should().Contain("no file is written");
	}
}