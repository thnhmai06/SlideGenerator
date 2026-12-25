/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents
 * File: ExcelWorksheet.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Documents.Workbooks;

namespace SlideFiller.Infrastructure.Documents.Adapters.Workbooks;

/// <summary>A worksheet read whole into memory: the used range as text.</summary>
/// <param name="name">The name of the worksheet.</param>
/// <param name="firstRow">The 1-based sheet row of the first used row.</param>
/// <param name="firstColumn">The 1-based sheet column of the first used column.</param>
/// <param name="rows">The used range; every row has the same length.</param>
/// <param name="errors">The columns that hold an error, for each row of the used range that has one, both from 0.</param>
internal sealed class ExcelWorksheet(
	string name,
	int firstRow,
	int firstColumn,
	IReadOnlyList<IReadOnlyList<string>> rows,
	IReadOnlyDictionary<int, IReadOnlySet<int>> errors) : Worksheet
{
	private static readonly IReadOnlySet<int> None = new HashSet<int>();

	/// <inheritdoc />
	public override WorksheetIdentifier Identifier => new(Name);

	/// <inheritdoc />
	public override string Name { get; } = name;

	/// <inheritdoc />
	public override int RowCount => rows.Count;

	/// <inheritdoc />
	public override int ColumnCount => rows.Count == 0 ? 0 : rows[0].Count;

	/// <inheritdoc />
	public override string GetCellValue(int row, int col)
	{
		var r = row - firstRow;
		var c = col - firstColumn;
		return r < 0 || r >= RowCount || c < 0 || c >= ColumnCount ? string.Empty : rows[r][c];
	}

	/// <inheritdoc />
	public override IReadOnlyList<string> GetRowValues(int rowIndex)
	{
		if (RowCount == 0 || rowIndex < 1) return [];
		return rowIndex > RowCount ? Enumerable.Repeat(string.Empty, ColumnCount).ToList() : rows[rowIndex - 1];
	}

	/// <inheritdoc />
	public override IReadOnlySet<int> GetRowErrors(int rowIndex)
	{
		return errors.GetValueOrDefault(rowIndex - 1, None);
	}
}