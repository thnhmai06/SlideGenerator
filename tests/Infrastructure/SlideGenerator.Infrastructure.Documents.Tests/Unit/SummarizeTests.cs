/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents.Tests
 * File: SummarizeTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;
using FluentAssertions;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Domain.Documents.Workbooks;
using Xunit;

namespace SlideGenerator.Infrastructure.Documents.Tests.Unit;

/// <summary>
///     Unit tests for the <c>Summarize</c> methods of the document models, against hand-coded stubs so they
///     need no Syncfusion license.
/// </summary>
public sealed class SummarizeTests
{
	/// <summary>A worksheet preview holds the header and at most <see cref="ReadOnlyWorksheet.MaxPreviewRows" /> rows.</summary>
	[Fact]
	public void Summarize_WorksheetWithManyRows_CapsThePreviewRows()
	{
		var sheet = new FakeWorksheet("Sheet1", rowCount: 100);

		var summary = sheet.Summarize(true);

		summary.Worksheet.Name.Should().Be("Sheet1");
		summary.Count.Should().Be(99, "the first row is the header");
		summary.Preview!.Value.Headers.Should().Equal("r1");
		summary.Preview.Value.Rows.Should().HaveCount(ReadOnlyWorksheet.MaxPreviewRows);
		summary.Preview.Value.Rows[0].Should().Equal("r2");
	}

	/// <summary>Without a preview request no row beyond the header is read.</summary>
	[Fact]
	public void Summarize_WorksheetWithoutPreview_ReadsOnlyTheHeader()
	{
		var sheet = new FakeWorksheet("Sheet1", rowCount: 10);

		var summary = sheet.Summarize(false);

		summary.Preview.Should().BeNull();
		sheet.RowsRead.Should().Equal(1);
	}

	/// <summary>A slide lists as image shapes only the shapes that hold a picture, and numbers itself by position.</summary>
	[Fact]
	public void Summarize_Slide_ListsOnlyPictureShapes()
	{
		var withImage = new FakeShape();
		withImage.SetImage(new MemoryStream([1, 2, 3]));
		var withoutImage = new FakeShape();
		var slide = new FakeSlide([withoutImage, withImage]);

		var summary = slide.Summarize();

		summary.ImageShapes.Should().ContainSingle();
		summary.Placeholders.Should().Equal("name");
		summary.Size.Should().Be(new SizeF(100, 50));
	}

	private sealed class FakeWorksheet(string name, int rowCount) : ReadOnlyWorksheet
	{
		public List<int> RowsRead { get; } = [];
		public override WorksheetIdentifier Identifier => new(name);
		public override string Name => name;
		public override int RowCount => rowCount;
		public override int ColumnCount => 1;

		public override string GetCellValue(int row, int col)
		{
			return $"r{row}";
		}

		public override IReadOnlyList<string> GetRowValues(int rowIndex)
		{
			RowsRead.Add(rowIndex);
			return [$"r{rowIndex}"];
		}
	}

	private sealed class FakeSlide(IReadOnlyList<Shape> shapes) : Slide
	{
		public override IEnumerable<Shape> Shapes => shapes;
		public override SlideIdentifier Identifier => new(1);
		public override SizeF Size => new(100, 50);
		public override IReadOnlyList<string> Placeholders => ["name"];

		public override string? GetPreview()
		{
			return null;
		}

		public override Slide Clone()
		{
			return new FakeSlide(shapes);
		}

		public override bool Equals(ReadOnlySlide? other)
		{
			return ReferenceEquals(this, other);
		}
	}
}
