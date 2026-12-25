/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Documents
 * File: WorksheetRows.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Documents.Workbooks;

namespace SlideFiller.Application.Documents.Logic;

/// <summary>
///     Reads the header and the rows of a worksheet into memory.
/// </summary>
public static class WorksheetRows
{
	/// <summary>Gets how the name of a column is matched with a header: trimmed and ignoring case.</summary>
	public static IEqualityComparer<ColumnIdentifier> Columns { get; } = new ColumnIdentifierComparer();

	/// <summary>Returns the headers that several columns of the worksheet have.</summary>
	/// <param name="worksheet">The worksheet.</param>
	public static IReadOnlySet<ColumnIdentifier> Duplicates(Worksheet worksheet)
	{
		var seen = new HashSet<ColumnIdentifier>(Columns);
		return worksheet.GetRowValues(1)
			.Where(header => !string.IsNullOrWhiteSpace(header))
			.Select(header => new ColumnIdentifier(header))
			.Where(column => !seen.Add(column))
			.ToHashSet(Columns);
	}

	/// <summary>
	///     Reads the header row (row 1) and returns a case-insensitive map of the column identifier → 0-based
	///     list index. The index matches the position returned by <see cref="Worksheet.GetRowValues" />, so
	///     callers can do <c>row[headerMap[colId]]</c> directly.
	/// </summary>
	/// <param name="worksheet">Worksheet to read the header from.</param>
	/// <returns>Dictionary keyed by <see cref="ColumnIdentifier" /> (ordinal-ignore-case), value is a 0-based list index.</returns>
	public static IReadOnlyDictionary<ColumnIdentifier, int> BuildHeaderToIndexMap(Worksheet worksheet)
	{
		var headerRow = worksheet.GetRowValues(1);
		var result = new Dictionary<ColumnIdentifier, int>(Columns);
		for (var i = 0; i < headerRow.Count; i++)
		{
			if (string.IsNullOrWhiteSpace(headerRow[i])) continue;
			var columnId = new ColumnIdentifier(headerRow[i]);
			result.TryAdd(columnId, i);
		}

		return result;
	}

	/// <summary>
	///     Restricts <paramref name="headerToIndex" /> to the columns named in <paramref name="usedColumns" />
	///     (the column headers visible to the job's instructions). When <paramref name="usedColumns" /> is
	///     <see langword="null" /> every column is used and the map is returned as-is.
	/// </summary>
	/// <param name="headerToIndex">The worksheet's full column map, as built by <see cref="BuildHeaderToIndexMap" />.</param>
	/// <param name="usedColumns">The columns to keep, or <see langword="null" /> to keep them all.</param>
	/// <returns>
	///     A case-insensitive map holding only the used columns (with their original indexes), or
	///     <paramref name="headerToIndex" /> itself when <paramref name="usedColumns" /> is <see langword="null" />.
	/// </returns>
	public static IReadOnlyDictionary<ColumnIdentifier, int> FilterColumns(
		IReadOnlyDictionary<ColumnIdentifier, int> headerToIndex, IReadOnlySet<ColumnIdentifier>? usedColumns)
	{
		if (usedColumns is null) return headerToIndex;

		var used = new HashSet<ColumnIdentifier>(usedColumns, Columns);
		var result = new Dictionary<ColumnIdentifier, int>(Columns);
		foreach (var (column, index) in headerToIndex)
			if (used.Contains(column))
				result[column] = index;

		return result;
	}

	/// <summary>
	///     Reads the requested data rows, calling <see cref="Worksheet.GetRowValues" /> exactly once per row.
	///     Element <c>i</c> of the result is the value map for <c>dataRows[i]</c>; each map is keyed by the columns
	///     of <paramref name="headerToIndex" /> (ordinal-ignore-case) and missing cells read as
	///     <see cref="string.Empty" />.
	/// </summary>
	/// <param name="worksheet">Worksheet to read from.</param>
	/// <param name="headerToIndex">Column → 0-based list index map, already filtered to the used columns.</param>
	/// <param name="dataRows">
	///     1-based data row indices; the worksheet row is <c>dataRow + 1</c> (row 1 = the header row).
	/// </param>
	/// <returns>One value map per entry of <paramref name="dataRows" />, in the same order.</returns>
	public static IReadOnlyList<IReadOnlyDictionary<ColumnIdentifier, string>> ReadRows(
		Worksheet worksheet, IReadOnlyDictionary<ColumnIdentifier, int> headerToIndex,
		IReadOnlyList<int> dataRows)
	{
		var result = new List<IReadOnlyDictionary<ColumnIdentifier, string>>(dataRows.Count);
		foreach (var dataRow in dataRows)
		{
			var row = worksheet.GetRowValues(dataRow + 1); // row 1 = header => data row N = absolute row N+1
			var values = new Dictionary<ColumnIdentifier, string>(
				headerToIndex.Count, Columns);
			foreach (var (column, index) in headerToIndex)
				values[column] = index < row.Count ? row[index] : string.Empty;
			result.Add(values);
		}

		return result;
	}

	/// <summary>Tells which columns of each requested row hold an error of the spreadsheet, such as <c>#N/A</c>.</summary>
	/// <param name="worksheet">Worksheet to read from.</param>
	/// <param name="headerToIndex">Column → 0-based list index map, already filtered to the used columns.</param>
	/// <param name="dataRows">1-based data row indices, as for <see cref="ReadRows" />.</param>
	/// <returns>One set per entry of <paramref name="dataRows" />, in the same order.</returns>
	public static IReadOnlyList<IReadOnlySet<ColumnIdentifier>> ReadErrors(
		Worksheet worksheet, IReadOnlyDictionary<ColumnIdentifier, int> headerToIndex, IReadOnlyList<int> dataRows)
	{
		IReadOnlySet<ColumnIdentifier> none = new HashSet<ColumnIdentifier>();
		return
		[
			.. dataRows.Select(row => worksheet.GetRowErrors(row + 1)).Select(errors => errors.Count == 0
				? none
				: headerToIndex.Where(column => errors.Contains(column.Value)).Select(column => column.Key)
					.ToHashSet(Columns))
		];
	}

	/// <summary>Equality on <see cref="ColumnIdentifier.Name" /> that ignores case and outer spaces.</summary>
	private sealed class ColumnIdentifierComparer : IEqualityComparer<ColumnIdentifier>
	{
		public bool Equals(ColumnIdentifier x, ColumnIdentifier y)
		{
			return string.Equals(x.Name.Trim(), y.Name.Trim(), StringComparison.OrdinalIgnoreCase);
		}

		public int GetHashCode(ColumnIdentifier obj)
		{
			return StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Name.Trim());
		}
	}
}