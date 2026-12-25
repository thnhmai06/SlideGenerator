/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: RowValues.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Application.Generation.Models;
using SlideFiller.Domain.Documents.Workbooks;

namespace SlideFiller.Application.Generation.Logic;

/// <summary>The text one instruction gives for one row.</summary>
/// <param name="Value">The text, empty when no column gives one.</param>
/// <param name="Column">The column it came from, or <see langword="null" /> without one.</param>
/// <param name="Skipped">The columns before it, which are blank or hold an error.</param>
internal sealed record RowText(string Value, string? Column, IReadOnlyList<SkippedColumn> Skipped);

/// <summary>Reads what a data row holds in the columns an instruction names.</summary>
internal static class RowValues
{
	/// <summary>
	///     Returns the trimmed value of the first non-empty column in <paramref name="columns" />,
	///     or <see cref="string.Empty" /> if none of them have a value for this row.
	/// </summary>
	internal static string GetSource(IReadOnlyDictionary<ColumnIdentifier, string> rowValues,
		IReadOnlyList<ColumnIdentifier> columns)
	{
		foreach (var col in columns)
		{
			var val = rowValues.GetValueOrDefault(col);
			if (string.IsNullOrWhiteSpace(val)) continue;
			return val.Trim();
		}

		return string.Empty;
	}

	/// <summary>
	///     Returns the text of the first column in <paramref name="columns" /> that has one. An error of the spreadsheet
	///     counts as blank. Columns the worksheet does not have are passed over.
	/// </summary>
	internal static RowText GetText(IReadOnlyDictionary<ColumnIdentifier, string> rowValues,
		IReadOnlySet<ColumnIdentifier> errors, IReadOnlyList<ColumnIdentifier> columns)
	{
		var skipped = new List<SkippedColumn>();
		foreach (var column in columns)
		{
			if (!rowValues.TryGetValue(column, out var value)) continue;

			var isError = errors.Contains(column);
			if (!isError && !string.IsNullOrWhiteSpace(value)) return new RowText(value.Trim(), column.Name, skipped);
			skipped.Add(new SkippedColumn(column.Name, isError ? value : null));
		}

		return new RowText(string.Empty, null, skipped);
	}
}