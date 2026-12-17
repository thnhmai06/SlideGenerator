/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Generation
 * File: RowValues.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Domain.Documents.Workbooks;

namespace SlideGenerator.Application.Generation.Logic;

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
}