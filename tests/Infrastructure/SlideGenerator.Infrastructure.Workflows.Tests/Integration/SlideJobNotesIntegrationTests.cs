/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Workflows.Tests
 * File: SlideJobNotesIntegrationTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Domain.Documents.Workbooks;
using SlideGenerator.Domain.Generation.Jobs;
using SlideGenerator.Domain.Generation.Recipes;
using SlideGenerator.Domain.Workflows.Workflows;
using Xunit;

namespace SlideGenerator.Infrastructure.Workflows.Tests.Integration;

/// <summary>What a job does with the parts of a template slide that are not on the slide itself.</summary>
[Trait("Category", "Integration")]
public sealed class SlideJobNotesIntegrationTests
{
	/// <summary>The speaker notes are filled from the row, like the slide.</summary>
	[Fact]
	public async Task Run_PlaceholderInNotes_FillsTheNotesOfEachRow()
	{
		await using var harness = new WorkflowTestHarness();

		var (_, output) = await RunAsync(harness, 1);

		using var presentation =
			await harness.OpenPresentationReadOnlyAsync(output, TestContext.Current.CancellationToken);
		var rows = presentation.Slides
			.Select(slide => (Title: slide.Shapes.Single(shape => shape.Name == "Title 1").DisplayText, slide.Notes))
			.ToList();
		rows.Should().HaveCount(2);
		rows.Select(row => row.Notes!.DisplayText).Should().OnlyHaveUniqueItems()
			.And.Equal(rows.Select(row => row.Title.Replace("Hello ", "Say  to ")));
	}

	/// <summary>The log says once, not once per row, what the generated slides lack.</summary>
	[Fact]
	public async Task Run_SlideWithALinkToAnother_WarnsOnce()
	{
		await using var harness = new WorkflowTestHarness();

		var (id, _) = await RunAsync(harness, 2);

		harness.ReadLog(id).Split("links to slides").Should().HaveCount(2);
	}

	private static async Task<(WorkflowId Id, string Output)> RunAsync(WorkflowTestHarness harness, int slide)
	{
		var output = Path.Combine(harness.TempRoot, "notes.pptx");
		var spec = harness.BuildSpec(rowRange: new IndexRangeFilter(1, 2), outputPath: output) with
		{
			Template = new PresentationSource(
				new PresentationIdentifier(Path.GetFullPath(Path.Combine("fixtures", "data", "Layouts.pptx"))),
				new SlideIdentifier(slide)),
			TextInstructions =
			[
				new TextInstruction(new HashSet<string> { "name" }, [new ColumnIdentifier("Url")])
			]
		};
		var workflow = await harness.StartAsync([spec]);
		await workflow.WaitIdleAsync().WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
		workflow.Status.Should().Be(WorkflowStatus.Complete, harness.ReadLog(workflow.Id));
		return (workflow.Id, output);
	}
}
