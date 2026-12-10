/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Documents
 * File: Worksheet.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Domain.Documents.Workbooks;

/// <summary>A worksheet, as a reader sees it.</summary>
public abstract class ReadOnlyWorksheet
{
	/// <summary>The most data rows a worksheet preview holds.</summary>
	public const int MaxPreviewRows = 20;

	/// <summary>Gets the identifier of the worksheet.</summary>
	public abstract WorksheetIdentifier Identifier { get; }

	/// <summary>Gets the name of the worksheet.</summary>
	public abstract string Name { get; }

	/// <summary>Gets the number of rows in the used range.</summary>
	public abstract int RowCount { get; }

	/// <summary>Gets the number of columns in the used range.</summary>
	public abstract int ColumnCount { get; }

	/// <summary>Returns the text of the cell at <paramref name="row" />, <paramref name="col" />.</summary>
	public abstract string GetCellValue(int row, int col);

	/// <summary>Returns the cell texts of the row at <paramref name="rowIndex" />.</summary>
	public abstract IReadOnlyList<string> GetRowValues(int rowIndex);

	/// <summary>
	///     Describes the worksheet. The first row is the header; the preview holds the header and up to
	///     <see cref="MaxPreviewRows" /> data rows.
	/// </summary>
	/// <param name="getPreview">Whether to read the preview rows.</param>
	public WorksheetSummary Summarize(bool getPreview)
	{
		var headers = GetRowValues(1);
		var count = Math.Max(0, RowCount - 1);
		WorksheetPreview? preview = null;
		if (getPreview)
		{
			var rows = new List<IReadOnlyList<string>>();
			for (var i = 2; i <= Math.Min(MaxPreviewRows, count) + 1; i++)
				rows.Add(GetRowValues(i));
			preview = new WorksheetPreview(headers, rows);
		}

		return new WorksheetSummary(new WorksheetIdentifier(Name), count, preview);
	}
}

/// <summary>A worksheet whose cells can be changed.</summary>
public abstract class Worksheet : ReadOnlyWorksheet
{
	/// <summary>Sets the text of the cell at <paramref name="row" />, <paramref name="col" />.</summary>
	public abstract void SetCellValue(int row, int col, string value);
}

/// <summary>
///     Identifies a worksheet by name within an already-known workbook context.
///     Use alongside <see cref="WorkbookIdentifier" /> when workbook context is supplied separately.
/// </summary>
/// <param name="Name">The name of the worksheet.</param>
public readonly record struct WorksheetIdentifier(string Name);

/// <summary>Holds the header and the first data rows of a worksheet.</summary>
/// <param name="Headers">The cell texts of the header row.</param>
/// <param name="Rows">The cell texts of the previewed data rows.</param>
public readonly record struct WorksheetPreview(
	IReadOnlyList<string> Headers,
	IReadOnlyList<IReadOnlyList<string>> Rows);

/// <summary>Describes a worksheet of a workbook.</summary>
/// <param name="Worksheet">Identifies the summarized worksheet.</param>
/// <param name="Count">The number of data rows, header excluded.</param>
/// <param name="Preview">The preview of the rows, or <see langword="null" /> when not requested.</param>
public sealed record WorksheetSummary(
	WorksheetIdentifier Worksheet,
	int Count,
	WorksheetPreview? Preview = null);