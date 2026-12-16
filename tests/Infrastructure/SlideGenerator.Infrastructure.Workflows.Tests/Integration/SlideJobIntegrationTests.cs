/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Workflows.Tests
 * File: SlideJobIntegrationTests.cs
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
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Domain.Documents.Workbooks;
using SlideGenerator.Domain.Generation.Jobs;
using SlideGenerator.Domain.Generation.Recipes;
using SlideGenerator.Domain.Generation.Rows;
using SlideGenerator.Domain.Images.Cropping;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;
using Xunit;

namespace SlideGenerator.Infrastructure.Workflows.Tests.Integration;

/// <summary>
///     Runs the real <see cref="SlideJob" /> pipeline end to end against the <c>Data.xlsx</c> / <c>Template.pptx</c>
///     fixtures: real Syncfusion workbook and presentation I/O, no mocked domain logic. Per AGENTS.md's "What NOT
///     to unit test", the per-row pipeline needs a Syncfusion license and real files.
/// </summary>
/// <remarks>
///     Requires <c>SYNCFUSION_LICENSE_KEY</c> or a populated <c>.env</c> file: an unlicensed Syncfusion registration
///     stamps a watermark shape onto slide 1 on every save, which crashes the job with a duplicate key.
/// </remarks>
[Trait("Category", "Integration")]
public sealed class SlideJobIntegrationTests
{
	private static readonly string WorkbookPath =
		Path.GetFullPath(Path.Combine("fixtures", "data", "Data.xlsx"));

	private static readonly string TemplatePath =
		Path.GetFullPath(Path.Combine("fixtures", "data", "Template.pptx"));

	private static readonly string FallbackImagePath =
		Path.GetFullPath(Path.Combine("fixtures", "faces", "single", "f_0.jpg"));

	/// <summary>
	///     Runs the pipeline against 3 rows of <c>Data.xlsx</c>, mapped onto the template's placeholders and its
	///     grouped <c>Picture 7</c> shape (filled from a local fallback image, so no network or OpenCV is involved),
	///     and checks the output genuinely holds composed text and a real cropped image.
	/// </summary>
	[Fact(DisplayName = "INTEGRATION: full pipeline job generation against real fixtures")]
	public async Task Run_RealFixtures_ProducesCompletedOutputWithComposedTextAndImage()
	{
		if (!File.Exists(FallbackImagePath))
			Assert.Skip("faces fixtures not downloaded: run the SlideGenerator.Image.Tests integration tests first");

		if (!WorkflowTestHarness.HasLicense())
			Assert.Skip("SYNCFUSION_LICENSE_KEY not set: add the secret to run this integration test");

		await using var harness = new WorkflowTestHarness();
		var outputPath = Path.Combine(harness.TempRoot, "output.pptx");
		var spec = new OutputPlan(
			new WorksheetSource(new WorkbookIdentifier(WorkbookPath), new WorksheetIdentifier("Data"),
				null, new IndexRangeFilter(1, 3)),
			new PresentationSource(new PresentationIdentifier(TemplatePath), new SlideIdentifier(1)),
			[
				new TextInstruction(new HashSet<string> { "Provider" }, [new ColumnIdentifier("Provider")]),
				new TextInstruction(new HashSet<string> { "Type" }, [new ColumnIdentifier("Type")]),
				new TextInstruction(new HashSet<string> { "ShouldDownload" }, [new ColumnIdentifier("ShouldDownload")]),
				new TextInstruction(new HashSet<string> { "Url" }, [new ColumnIdentifier("Url")])
			],
			[
				new ImageInstruction(
					new HashSet<ShapeIdentifier> { new("Picture 7") },
					[],
					new ImageEditInstruction([new AnchorOption { Type = AnchorType.Image }]),
					FallbackImagePath)
			],
			outputPath);

		var workflow = await harness.StartAsync([spec]);
		await workflow.WaitIdleAsync().WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

		workflow.Status.Should().Be(WorkflowStatus.Complete, harness.ReadLog(workflow.Id));
		var job = workflow.Slides.Single();
		job.Status.Should().Be(JobStatus.Complete);
		job.State.Phase.Should().Be(GenerationPhase.Done);
		job.State.CurrentRow.Should().Be(3);
		File.Exists(outputPath).Should().BeTrue();

		using var output =
			await harness.OpenPresentationReadOnlyAsync(outputPath, TestContext.Current.CancellationToken);
		output.SlideCount.Should().Be(3);

		var shapes = output.Slides.First().Shapes.ToList();
		var allText = string.Concat(shapes.Select(s => s.DisplayText));
		allText.Should().NotContain("{{", "every Mustache placeholder must have been resolved");
		allText.Should().Contain("Google Drive", "row 1's Provider column must have been composed in");

		var pictureShape = shapes.FirstOrDefault(s => s.Identifier == new ShapeIdentifier("Picture 7"));
		pictureShape.Should().NotBeNull("the grouped image shape must be reachable by identifier");
		using var pictureImage = pictureShape.OpenImage();
		pictureImage.Should().NotBeNull("the fallback image must have been cropped and assigned");
		pictureShape.Bounds.Width.Should().BeGreaterThan(50, "Bounds must report real pixel dimensions");
	}

	/// <summary>
	///     Every row of a job is reported as <c>Processing</c> and later as <c>Done</c>, under the workflow id and the
	///     index of the job that generated it.
	/// </summary>
	[Fact(DisplayName = "INTEGRATION: every generated row is reported Processing before Done")]
	public async Task Run_RealFixtures_ReportsEachRowProcessingBeforeDone()
	{
		if (!File.Exists(FallbackImagePath))
			Assert.Skip("faces fixtures not downloaded: run the SlideGenerator.Image.Tests integration tests first");

		if (!WorkflowTestHarness.HasLicense())
			Assert.Skip("SYNCFUSION_LICENSE_KEY not set: add the secret to run this integration test");

		await using var harness = new WorkflowTestHarness();
		var spec = new OutputPlan(
			new WorksheetSource(new WorkbookIdentifier(WorkbookPath), new WorksheetIdentifier("Data"),
				null, new IndexRangeFilter(1, 3)),
			new PresentationSource(new PresentationIdentifier(TemplatePath), new SlideIdentifier(1)),
			[new TextInstruction(new HashSet<string> { "Provider" }, [new ColumnIdentifier("Provider")])],
			[],
			Path.Combine(harness.TempRoot, "rows.pptx"));

		var workflow = await harness.StartAsync([spec]);
		await workflow.WaitIdleAsync().WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

		workflow.Status.Should().Be(WorkflowStatus.Complete, harness.ReadLog(workflow.Id));
		var job = workflow.Slides.Single();
		var events = harness.Events.All.OfType<RowProgressed>().ToList();
		events.Should().OnlyContain(e => e.Id == workflow.Id && e.Job == job.Index);
		var rows = events.Select(e => e.Row).Distinct().ToList();
		rows.Should().HaveCount(3);
		foreach (var row in rows)
		{
			var statuses = events.Where(e => e.Row == row && e.Stage == RowStage.None).Select(e => e.Status).ToList();
			statuses.Should().Equal(RowStatus.Processing, RowStatus.Done);
			events.Last(e => e.Row == row).Status.Should().Be(RowStatus.Done, "nothing follows a finished row");
		}
	}
}