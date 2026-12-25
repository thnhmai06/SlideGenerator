/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents.Tests
 * File: WorkbookCellTextTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Globalization;
using FluentAssertions;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Infrastructure.Documents.Services;
using Xunit;

namespace SlideFiller.Infrastructure.Documents.Tests.Integration;

/// <summary>
///     What a cell reads as: the text Excel shows. <c>Cells.xlsx</c> was made with openpyxl; in its sheet
///     <c>Cells</c> column A is a label and column B the cell.
/// </summary>
[Trait("Category", "Integration")]
public sealed class WorkbookCellTextTests
{
	private static readonly string Path = System.IO.Path.Combine("fixtures", "data", "Cells.xlsx");

	/// <summary>Under en-US every kind of cell reads as Excel shows it.</summary>
	[Theory]
	[InlineData("date", "05/03/2026")]
	[InlineData("date14", "3/5/2026")]
	[InlineData("long", "2026-03-05 14:07")]
	[InlineData("pct", "25.6%")]
	[InlineData("money", "1,234,567.50 ₫")]
	[InlineData("zeros", "00007")]
	[InlineData("gen", "0.3")]
	[InlineData("big", "1234567890123")]
	[InlineData("third", "0.333333333333333")]
	[InlineData("small", "1.234E-05")]
	[InlineData("int", "20")]
	[InlineData("neg", "(5.50)")]
	[InlineData("bool", "TRUE")]
	[InlineData("err", "#DIV/0!")]
	[InlineData("form", "")]
	[InlineData("text", "0012")]
	[InlineData("dur", "27:05")]
	[InlineData("time", "08:05")]
	[InlineData("sci", "1.23E+04")]
	public async Task GetCellValue_EnUs_IsWhatExcelShows(string label, string expected)
	{
		(await Read(CultureInfo.GetCultureInfo("en-US"), label)).Should().Be(expected);
	}

	/// <summary>Under vi-VN the separators follow the culture.</summary>
	[Theory]
	[InlineData("gen", "0,3")]
	[InlineData("money", "1.234.567,50 ₫")]
	[InlineData("pct", "25,6%")]
	public async Task GetCellValue_ViVn_FollowsTheCulture(string label, string expected)
	{
		(await Read(CultureInfo.GetCultureInfo("vi-VN"), label)).Should().Be(expected);
	}

	/// <summary>The system date format follows the short date pattern of the culture.</summary>
	[Fact]
	public async Task GetCellValue_SystemDateFormat_FollowsTheCulture()
	{
		var culture = (CultureInfo)CultureInfo.GetCultureInfo("vi-VN").Clone();
		culture.DateTimeFormat.ShortDatePattern = "dd/MM/yyyy";

		(await Read(culture, "date14")).Should().Be("05/03/2026");
	}

	/// <summary>Only the cell with an error of Excel is one, at its place in the used range.</summary>
	[Fact]
	public async Task GetRowErrors_ErrorCell_IsTheOnlyOne()
	{
		using var workbook = await Open();
		var sheet = workbook.GetWorksheet(new WorksheetIdentifier("Cells"))!;

		foreach (var row in Enumerable.Range(1, sheet.RowCount))
			sheet.GetRowErrors(row).Should().Equal(sheet.GetRowValues(row)[0] == "err" ? [1] : []);
	}

	/// <summary>The used range ignores a cell that only has a fill colour.</summary>
	[Fact]
	public async Task Offset_FillOnlyCell_IsNotUsedRange()
	{
		using var workbook = await Open();
		var sheet = workbook.GetWorksheet(new WorksheetIdentifier("Offset"))!;

		sheet.RowCount.Should().Be(3);
		sheet.ColumnCount.Should().Be(3);
		sheet.GetRowValues(1).Should().Equal("Name", "", "");
		sheet.GetCellValue(4, 3).Should().Be("Name");
	}

	/// <summary>A sheet with nothing in it has no rows.</summary>
	[Fact]
	public async Task Empty_Sheet_HasNoRows()
	{
		using var workbook = await Open();

		workbook.GetWorksheet(new WorksheetIdentifier("Empty"))!.RowCount.Should().Be(0);
	}

	private static async Task<Workbook> Open()
	{
		return (await new ExcelWorkbookService().OpenWorkbookAsync(new WorkbookIdentifier(Path),
			TestContext.Current.CancellationToken)).Require();
	}

	private static async Task<string> Read(CultureInfo culture, string label)
	{
		var saved = CultureInfo.CurrentCulture;
		CultureInfo.CurrentCulture = culture;
		try
		{
			using var workbook = await Open();
			var sheet = workbook.GetWorksheet(new WorksheetIdentifier("Cells"))!;
			var row = Enumerable.Range(1, sheet.RowCount).Select(sheet.GetRowValues)
				.First(values => values[0] == label);
			return row[1];
		}
		finally
		{
			CultureInfo.CurrentCulture = saved;
		}
	}
}