/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents
 * File: CellText.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Globalization;
using ExcelDataReader;
using ExcelNumberFormat;

namespace SlideGenerator.Infrastructure.Documents.Adapters.Workbooks;

/// <summary>Turns the cell under a reader into the text Excel shows for it.</summary>
internal static class CellText
{
	/// <summary>Returns the displayed text of the cell at <paramref name="column" /> of the current row.</summary>
	/// <param name="reader">The reader, positioned on a row.</param>
	/// <param name="column">The 0-based column.</param>
	public static string Read(IExcelDataReader reader, int column)
	{
		var error = reader.GetCellError(column);
		if (error is not null)
			return error switch
			{
				CellError.NULL => "#NULL!",
				CellError.DIV0 => "#DIV/0!",
				CellError.VALUE => "#VALUE!",
				CellError.REF => "#REF!",
				CellError.NAME => "#NAME?",
				CellError.NUM => "#NUM!",
				CellError.NA => "#N/A",
				CellError.GETTING_DATA => "#GETTING_DATA",
				_ => string.Empty
			};

		var value = reader.GetValue(column);
		switch (value)
		{
			case null:
				return string.Empty;
			case bool flag:
				return flag ? "TRUE" : "FALSE";
		}

		// The stored fraction of a day is inexact (27:04:59.9999999 for 27:05) and the format cuts instead of rounding.
		if (value is TimeSpan span)
			value = TimeSpan.FromMilliseconds(Math.Round(span.TotalMilliseconds));

		var culture = CultureInfo.CurrentCulture;
		var code = reader.GetNumberFormatString(column, culture);
		if (string.IsNullOrEmpty(code)) code = "General";
		// Unformatted text keeps its leading and trailing spaces.
		if (value is string text && code is "General" or "@") return text;
		return new NumberFormat(code).Format(value, culture);
	}
}
