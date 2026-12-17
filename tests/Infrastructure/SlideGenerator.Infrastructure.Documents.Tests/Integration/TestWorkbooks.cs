/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents.Tests
 * File: TestWorkbooks.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace SlideGenerator.Infrastructure.Documents.Tests.Integration;

/// <summary>Writes small one-sheet workbooks for tests.</summary>
internal static partial class TestWorkbooks
{
	/// <summary>Creates an <c>.xlsx</c> with one sheet whose cells hold the given texts.</summary>
	/// <param name="path">Where to write the file.</param>
	/// <param name="cells">The text of each cell, by reference such as <c>"B3"</c>.</param>
	public static void Create(string path, IReadOnlyDictionary<string, string> cells)
	{
		using var document = SpreadsheetDocument.Create(path, SpreadsheetDocumentType.Workbook);
		var workbookPart = document.AddWorkbookPart();
		var sheetData = new SheetData();
		foreach (var row in cells.GroupBy(cell => RowOf(cell.Key)).OrderBy(group => group.Key))
			sheetData.Append(new Row(row.Select(cell => (OpenXmlElement)new Cell
			{
				CellReference = cell.Key,
				DataType = CellValues.InlineString,
				InlineString = new InlineString(new Text(cell.Value))
			})) { RowIndex = (uint)row.Key });

		workbookPart.AddNewPart<WorksheetPart>().Worksheet = new Worksheet(sheetData);
		workbookPart.Workbook = new Workbook(new Sheets(new Sheet
		{
			Id = workbookPart.GetIdOfPart(workbookPart.WorksheetParts.Single()),
			SheetId = 1,
			Name = "Sheet1"
		}));
	}

	private static int RowOf(string reference)
	{
		return int.Parse(DigitsRegex().Match(reference).Value);
	}

	[GeneratedRegex(@"\d+")]
	private static partial Regex DigitsRegex();
}
