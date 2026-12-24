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
///     A job works on the result itself: an existing one stays until the first save, and from then on the file holds
///     every slide that was saved.
/// </summary>
public sealed class WorksheetOutputIntegrationTests
{
	private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(60);

	private static readonly byte[] PreviousResult = [1, 2, 3, 4, 5];

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	/// <summary>A completed job replaces an existing result and leaves nothing beside it.</summary>
	[Fact]
	public async Task Job_Completes_ReplacesAnExistingResult()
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
		Directory.GetFiles(harness.TempRoot, "*.pptx").Should().Equal(outputPath);
	}

	/// <summary>
	///     While a job runs nobody else has its file, and stopping it saves the slides that are finished, which stay.
	/// </summary>
	[Fact]
	public async Task Job_IsStoppedMidway_HoldsTheFileThenKeepsTheFinishedSlides()
	{
		await using var harness = new WorkflowTestHarness();
		var outputPath = Path.Combine(harness.TempRoot, "result.pptx");
		await File.WriteAllBytesAsync(outputPath, PreviousResult, Ct);
		harness.Events.SavesAfter = _ => false;
		var held = false;
		harness.Events.On = @event =>
		{
			if (@event is not RowProgressed { Status: RowStatus.Done, Slide: 3 } done) return;
			harness.Events.On = null;
			try
			{
				File.OpenRead(outputPath).Dispose();
			}
			catch (IOException)
			{
				held = true;
			}

			harness.Runtime.Stop([done.Run]);
		};

		var workflow = await harness.StartAsync([harness.BuildSpec(outputPath: outputPath)]);
		await harness.IdleAsync();

		held.Should().BeTrue("nobody may open the old result while the job runs");
		workflow.Worksheets[0].Status.Should().Be(Status.Cancelled);
		(await harness.TextsOfAsync(outputPath, Ct)).Should().HaveCount(3);
		var view = harness.Runtime.List().Single().Jobs.Single();
		(view.Current, view.Total).Should().Be((3, 18));
		Directory.Exists(Path.Combine(harness.TempRoot, "working", "test")).Should().BeFalse();
	}

	/// <summary>
	///     The saved row never exceeds the slides held by the presentation ("the DB is never ahead of the file"):
	///     after pausing at the first periodic save, the persisted row is at most the file's slide count.
	/// </summary>
	[Fact]
	public async Task Job_PersistedRowNeverExceedsTheSlidesInTheFile()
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
		using var saved = await harness.OpenPresentationReadOnlyAsync(outputPath, Ct);
		saved.SlideCount.Should().BeGreaterThanOrEqualTo(persisted.Saved,
			"the database must never be ahead of the file");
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
		using (var saved = await harness.OpenPresentationReadOnlyAsync(outputPath, Ct))
		{
			saved.SlideCount.Should().Be(persisted.Saved);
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
		harness.ReadLog(workflow.Name).Should().Contain("nothing to make");
	}
}