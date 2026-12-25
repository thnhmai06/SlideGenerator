/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents.Tests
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
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using Xunit;

namespace SlideFiller.Infrastructure.Documents.Tests.Unit;

/// <summary>
///     Unit tests for the <c>Summarize</c> methods of the document models, against hand-coded stubs.
/// </summary>
public sealed class SummarizeTests
{
	/// <summary>A worksheet summary counts every row below the header, blank ones too, and reads only the header.</summary>
	[Fact]
	public void Summarize_Worksheet_CountsRecordsAndReadsOnlyTheHeader()
	{
		var sheet = new FakeWorksheet("Sheet1", 100);

		var summary = sheet.Summarize();

		summary.Name.Should().Be("Sheet1");
		summary.Rows.Should().Be(99);
		summary.Headers.Should().Equal("r1");
		sheet.RowsRead.Should().Equal(1);
	}

	/// <summary>A preview holds the first records the filter keeps, numbered in the worksheet.</summary>
	[Fact]
	public void Preview_Filtered_GivesTheFirstKeptRecords()
	{
		var sheet = new FakeWorksheet("Sheet1", 100);

		var preview = sheet.Preview(new IndexRangeFilter(31, 80));

		preview.Total.Should().Be(50);
		preview.Rows.Should().HaveCount(Worksheet.MaxPreviewRows);
		preview.Rows[0].Row.Should().Be(31);
		preview.Rows[0].Values.Should().Equal("r32");
	}

	/// <summary>A slide lists only the shapes that hold a picture, with their frames.</summary>
	[Fact]
	public void Summarize_Slide_ListsOnlyPictureShapes()
	{
		var withImage = new FakeShape(true);
		var withoutImage = new FakeShape(false);
		var slide = new FakeSlide([withoutImage, withImage]);

		var summary = slide.Summarize();

		summary.Shapes.Should().ContainSingle();
		summary.Placeholders.Should().Equal("name");
		summary.NotePlaceholders.Should().Equal("note");
		(summary.Width, summary.Height).Should().Be((100, 50));
	}

	private sealed class FakeWorksheet(string name, int rowCount) : Worksheet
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

		public override IReadOnlySet<int> GetRowErrors(int rowIndex)
		{
			return new HashSet<int>();
		}
	}

	private sealed class FakeShape(bool hasImage) : Shape
	{
		public override string Name => "FakeShape";
		public override ShapeIdentifier Identifier => new(Name);
		public override RectangleF Bounds => RectangleF.Empty;

		public override Stream? OpenImage()
		{
			return hasImage ? new MemoryStream([1, 2, 3], false) : null;
		}

		public override void LinkImage(string picture)
		{
			throw new NotSupportedException();
		}
	}

	private sealed class FakeSlide(IReadOnlyList<Shape> shapes) : Slide
	{
		public override IEnumerable<Shape> Shapes => shapes;
		public override SlideIdentifier Identifier => new(1);
		public override SizeF Size => new(100, 50);
		public override IReadOnlyList<string> Placeholders => ["name"];
		public override IReadOnlyList<string> NotePlaceholders => ["note"];
		public override IReadOnlyList<TextBox> TextBoxes => [];
		public override TextBox? Notes => null;

		public override IReadOnlyList<string> Uncopyable => [];

		public override bool Equals(ReadOnlySlide? other)
		{
			return ReferenceEquals(this, other);
		}
	}
}