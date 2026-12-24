/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Documents
 * File: WorksheetProblem.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Shared;

namespace SlideFiller.Domain.Documents.Workbooks;

/// <summary>Why a worksheet cannot be used.</summary>
/// <param name="Path">The workbook.</param>
/// <param name="Worksheet">The name of the worksheet.</param>
public abstract record WorksheetProblem(string Path, string Worksheet) : Problem
{
	/// <summary>The workbook has no such worksheet.</summary>
	/// <param name="Path">The workbook.</param>
	/// <param name="Worksheet">The name of the worksheet.</param>
	public sealed record NotFound(string Path, string Worksheet) : WorksheetProblem(Path, Worksheet)
	{
		/// <inheritdoc />
		public override string Message => $"The workbook '{Path}' has no worksheet '{Worksheet}'.";
	}

	/// <summary>The row filter makes no sense, such as an end before its start.</summary>
	/// <param name="Path">The workbook.</param>
	/// <param name="Worksheet">The name of the worksheet.</param>
	public sealed record InvalidRowFilter(string Path, string Worksheet) : WorksheetProblem(Path, Worksheet)
	{
		/// <inheritdoc />
		public override string Message => $"The row filter of worksheet '{Worksheet}' in '{Path}' is not valid.";
	}

	/// <summary>The worksheet has no row, while others of its workbook do.</summary>
	/// <param name="Path">The workbook.</param>
	/// <param name="Worksheet">The name of the worksheet.</param>
	public sealed record NoRows(string Path, string Worksheet) : WorksheetProblem(Path, Worksheet)
	{
		/// <inheritdoc />
		public override string Message => $"The worksheet '{Worksheet}' in '{Path}' has no row.";
	}

	/// <summary>The recipe names a column the worksheet does not have.</summary>
	/// <param name="Path">The workbook.</param>
	/// <param name="Worksheet">The name of the worksheet.</param>
	/// <param name="Column">The column as the recipe names it.</param>
	public sealed record ColumnNotFound(string Path, string Worksheet, string Column)
		: WorksheetProblem(Path, Worksheet)
	{
		/// <inheritdoc />
		public override string Message => $"The worksheet '{Worksheet}' in '{Path}' has no column '{Column}'.";
	}

	/// <summary>Several columns have the header the recipe names; the first one is used.</summary>
	/// <param name="Path">The workbook.</param>
	/// <param name="Worksheet">The name of the worksheet.</param>
	/// <param name="Column">The column as the recipe names it.</param>
	public sealed record DuplicateColumn(string Path, string Worksheet, string Column)
		: WorksheetProblem(Path, Worksheet)
	{
		/// <inheritdoc />
		public override string Message =>
			$"The worksheet '{Worksheet}' in '{Path}' has several columns '{Column}'; the first one is used.";
	}
}
