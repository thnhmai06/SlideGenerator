/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents.Tests
 * File: DocumentGoldenTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.Encodings.Web;
using System.Text.Json;
using FluentAssertions;
using SlideGenerator.Application.Documents.Ports;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Domain.Documents.Workbooks;
using SlideGenerator.Infrastructure.Documents.Services;
using Syncfusion.Licensing;
using Xunit;
using MustacheEngine = SlideGenerator.Infrastructure.Documents.Services.MustacheEngine;

namespace SlideGenerator.Infrastructure.Documents.Tests.Integration;

/// <summary>
///     What a reader sees in real files, pinned in <c>fixtures/golden</c>: every shape with its frame, text runs and
///     picture, and every row of the workbook. <c>Layouts.pptx</c> was made with python-pptx; it holds scaled nested
///     groups, placeholders that inherit their frame, a line break, a field, a chart, a table, a connector, notes and
///     links.
/// </summary>
[Trait("Category", "Integration")]
public sealed class DocumentGoldenTests
{
	private static readonly JsonSerializerOptions Json = new()
		{ WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

	/// <summary>Registers the Syncfusion license before each test.</summary>
	public DocumentGoldenTests()
	{
		SyncfusionLicenseProvider.RegisterLicense(SyncfusionLicense.Key);
	}

	/// <summary>The shapes of every slide are the pinned ones; a frame may differ by less than half a pixel.</summary>
	[Theory]
	[InlineData("Template")]
	[InlineData("Layouts")]
	public async Task Shapes_RealPresentation_AreThePinnedOnes(string name)
	{
		IPresentationService service = new SfPresentationService(new MustacheEngine());
		using var presentation = await service.OpenPresentationReadOnlyAsync(
			new PresentationIdentifier(Path.Combine("fixtures", "data", $"{name}.pptx")),
			TestContext.Current.CancellationToken);
		var actual = presentation.Slides.Select(slide => slide.Shapes.Select(Describe).ToList()).ToList();

		actual.Should().BeEquivalentTo(Pinned(name + "-shapes", actual), options => options.WithStrictOrdering()
			.Using<float>(context => context.Subject.Should().BeApproximately(context.Expectation, 0.5f))
			.WhenTypeIs<float>());
	}

	/// <summary>The header and the rows of the worksheets are the pinned ones.</summary>
	[Fact]
	public async Task Rows_RealWorkbook_AreThePinnedOnes()
	{
		IWorkbookService service = new SfWorkbookService();
		using var workbook = await service.OpenWorkbookReadOnlyAsync(
			new WorkbookIdentifier(Path.Combine("fixtures", "data", "Data.xlsx")), TestContext.Current.CancellationToken);
		var actual = workbook.Worksheets.Select(sheet => new SheetView(sheet.Name, sheet.ColumnCount,
			Enumerable.Range(1, sheet.RowCount).Select(sheet.GetRowValues).ToList())).ToList();

		actual.Should().BeEquivalentTo(Pinned("Data-rows", actual), options => options.WithStrictOrdering());
	}

	private static ShapeView Describe(ReadOnlyShape shape)
	{
		var bounds = shape.Bounds;
		return new ShapeView(shape.Name, bounds.X, bounds.Y, bounds.Width, bounds.Height, shape.HasImage,
			shape.DisplayText,
			shape.ParagraphCount == 0
				? []
				: shape.Paragraphs.Select(paragraph => paragraph.TextParts.Select(part => part.Text).ToList()).ToList());
	}

	/// <summary>Reads a golden file. A missing one is written next to the test output, to be reviewed and committed.</summary>
	private static T Pinned<T>(string name, T actual)
	{
		var path = Path.Combine("fixtures", "golden", $"{name}.json");
		if (File.Exists(path)) return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Json)!;

		var received = Path.GetFullPath($"{name}.received.json");
		File.WriteAllText(received, JsonSerializer.Serialize(actual, Json));
		throw new FileNotFoundException($"No golden file; what was read is in '{received}'.", path);
	}

	private sealed record ShapeView(string Name, float X, float Y, float Width, float Height, bool HasImage,
		string Text, List<List<string>> Paragraphs);

	private sealed record SheetView(string Name, int Columns, List<IReadOnlyList<string>> Rows);
}
