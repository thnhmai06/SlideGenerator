/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Documents
 * File: Worksheet.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Domain.Documents.Workbooks;

/// <summary>A worksheet, as a reader sees it.</summary>
public abstract class Worksheet
{
	/// <summary>The most rows a preview holds.</summary>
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
	///     Returns which cells of the row at <paramref name="rowIndex" /> hold an error of the spreadsheet, such as
	///     <c>#N/A</c>, as positions in <see cref="GetRowValues" />. A cell where someone typed such a text holds none.
	/// </summary>
	public abstract IReadOnlySet<int> GetRowErrors(int rowIndex);

	/// <summary>Describes the worksheet. The first row is the header, every row below it is data.</summary>
	public WorksheetSummary Summarize()
	{
		return new WorksheetSummary(Name, Records, GetRowValues(1));
	}

	/// <summary>Gets the first <see cref="MaxPreviewRows" /> rows that <paramref name="filter" /> keeps.</summary>
	public RowPreview Preview(RowFilter filter)
	{
		var kept = filter.GetIndices(Records).ToList();
		var rows = kept.Take(MaxPreviewRows)
			.Select(record => new PreviewRow(record, GetRowValues(record + 1)))
			.ToList();
		return new RowPreview(kept.Count, rows);
	}

	private int Records => Math.Max(0, RowCount - 1);
}

/// <summary>
///     Identifies a worksheet by name within an already-known workbook context.
///     Use alongside <see cref="WorkbookIdentifier" /> when workbook context is supplied separately.
/// </summary>
/// <param name="Name">The name of the worksheet.</param>
public readonly record struct WorksheetIdentifier(string Name);

/// <summary>Describes a worksheet of a workbook.</summary>
/// <param name="Name">The name of the worksheet.</param>
/// <param name="Rows">The number of data rows, header excluded.</param>
/// <param name="Headers">The cell texts of the header row.</param>
public sealed record WorksheetSummary(string Name, int Rows, IReadOnlyList<string> Headers);

/// <summary>One row of a worksheet.</summary>
/// <param name="Row">The number of the row in the worksheet, from 1.</param>
/// <param name="Values">The cell texts in the order of the headers.</param>
public sealed record PreviewRow(int Row, IReadOnlyList<string> Values);

/// <summary>The first rows that a filter keeps.</summary>
/// <param name="Total">The number of rows the filter keeps.</param>
/// <param name="Rows">The first of them.</param>
public sealed record RowPreview(int Total, IReadOnlyList<PreviewRow> Rows);
