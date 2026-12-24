/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows.Tests
 * File: WorksheetOutputIntegrationTests.cs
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
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Jobs;
using Xunit;

namespace SlideFiller.Infrastructure.Workflows.Tests.Integration;

/// <summary>
///     A job makes its slides in the working folder, joins them into a <c>.partial</c> file and only replaces the final result once every row has
///     been generated: an existing result survives a cancelled run, and a completed run swaps the new presentation
///     in and leaves no working file behind.
/// </summary>
public sealed class WorksheetOutputIntegrationTests
{
	private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(60);

	private static readonly byte[] PreviousResult = [1, 2, 3, 4, 5];

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	private static string PartialOf(string outputPath)
	{
		return Path.ChangeExtension(outputPath, ".partial.pptx");
	}

	private static string LightOf(WorkflowTestHarness harness, string outputPath)
	{
		var name = Path.GetFileNameWithoutExtension(outputPath);
		return Path.Combine(harness.TempRoot, "working", "test", "book", name, name + ".pptx");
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

		workflow.Status.Should().Be(Status.Complete, harness.ReadLog(workflow.Name));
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
		await WorkflowTestHarness.WaitUntilAsync(() => File.Exists(LightOf(harness, outputPath)), TestTimeout,
			"the working file exists", Ct);
		var open = () => File.OpenRead(outputPath).Dispose();
		open.Should().Throw<IOException>("nobody may open the old result while the job runs");

		harness.Runtime.Stop([workflow.Name]).Should().Equal(Outcome.Accepted);
		await harness.IdleAsync();

		workflow.Worksheets[0].Status.Should().Be(Status.Cancelled);
		(await File.ReadAllBytesAsync(outputPath, Ct)).Should().Equal(PreviousResult);
		File.Exists(PartialOf(outputPath)).Should().BeFalse();
		File.Exists(LightOf(harness, outputPath)).Should().BeFalse();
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
		harness.PauseAfter(1);
		var workflow = await harness.StartAsync([harness.BuildSpec(outputPath: outputPath)]);
		await harness.IdleAsync();
		await harness.Store.FlushAsync();

		var persisted = harness.Codec.Read<WorksheetState>(
			(await harness.Store.LoadAllAsync()).Single().Jobs.Single().State);
		persisted.Saved.Should().BeGreaterThanOrEqualTo(1);
		using var partial = await harness.OpenPresentationReadOnlyAsync(LightOf(harness, outputPath), Ct);
		partial.SlideCount.Should().BeGreaterThanOrEqualTo(persisted.Saved,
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

		GenerationRun workflow;
		await using (File.Open(outputPath, FileMode.Open, FileAccess.Read, FileShare.None))
		{
			workflow = await harness.StartAsync([
				harness.BuildSpec(rowRange: range, outputPath: outputPath), harness.BuildSpec(rowRange: range)
			]);
			await harness.IdleAsync();
		}

		workflow.Worksheets.Select(job => job.Status).Should().Equal(Status.Failed, Status.Complete);
		workflow.Status.Should().Be(Status.Failed);
		harness.Runtime.List().Single().Jobs[0].Error!.Message.Should().Contain("result.pptx");
		(await File.ReadAllBytesAsync(outputPath, Ct)).Should().Equal(PreviousResult);
		File.Exists(PartialOf(outputPath)).Should().BeFalse("the file is checked before any work");

		harness.Runtime.ResumeJobs([new JobRef(workflow.Name, workflow.Jobs[0].Name)]).Should().Equal(Outcome.Accepted);
		await harness.IdleAsync();

		workflow.Status.Should().Be(Status.Complete, harness.ReadLog(workflow.Name));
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
		// The job waits after its fourth slide, and no save is due before the pause.
		using var hold = new ManualResetEventSlim();
		var spec = harness.BuildSpec(outputPath: outputPath);
		harness.Events.SavesAfter = _ => false;
		var rows = 0;
		harness.Events.Holding = e => e is RowProgressed { Status: RowStatus.Done } slide && slide.Worksheet == spec.Name &&
		                              Interlocked.Increment(ref rows) == 4
			? hold
			: null;
		var workflow = await harness.StartAsync([spec, uninterrupted]);
		var job = new JobRef(workflow.Name, workflow.Jobs[0].Name);
		await WorkflowTestHarness.WaitUntilAsync(() => Volatile.Read(ref rows) == 4, TestTimeout, "four rows are done",
			Ct);

		var pause = harness.Runtime.PauseJobs([job]);
		hold.Set();
		pause.Should().Equal(Outcome.Accepted);
		await harness.IdleAsync();

		await harness.Store.FlushAsync();
		var persisted = harness.Codec.Read<WorksheetState>(
			(await harness.Store.LoadAllAsync()).Single().Jobs.Single(row => row.Name == job.Job).State);
		persisted.Saved.Should().Be(4, "only the pause saved them");
		using (var partial = await harness.OpenPresentationReadOnlyAsync(LightOf(harness, outputPath), Ct))
		{
			partial.SlideCount.Should().Be(persisted.Saved);
		}

		harness.Runtime.ResumeJobs([job]).Should().Equal(Outcome.Accepted);
		await harness.IdleAsync();

		workflow.Status.Should().Be(Status.Complete, harness.ReadLog(workflow.Name));
		var resumed = await harness.TextsOfAsync(outputPath, Ct);
		resumed.Should().HaveCount(18).And.OnlyHaveUniqueItems("every row has its own link");
		resumed.Should().Equal(await harness.TextsOfAsync(uninterrupted.PresentationPath, Ct));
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

		workflow.Status.Should().Be(Status.Complete, harness.ReadLog(workflow.Name));
		(await File.ReadAllBytesAsync(outputPath, Ct)).Should().Equal(PreviousResult);
		File.Exists(PartialOf(outputPath)).Should().BeFalse();
		harness.ReadLog(workflow.Name).Should().Contain("nothing to make");
	}
}