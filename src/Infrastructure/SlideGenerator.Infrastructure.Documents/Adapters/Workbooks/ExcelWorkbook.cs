/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents
 * File: ExcelWorkbook.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Domain.Documents.Workbooks;

namespace SlideGenerator.Infrastructure.Documents.Adapters.Workbooks;

/// <summary>A workbook read whole into memory.</summary>
/// <param name="identifier">The identifier the workbook was opened with.</param>
/// <param name="worksheets">The worksheets in order.</param>
internal sealed class ExcelWorkbook(WorkbookIdentifier identifier, IReadOnlyList<ExcelWorksheet> worksheets) : Workbook
{
	/// <inheritdoc />
	public override WorkbookIdentifier Identifier { get; } = identifier;

	/// <inheritdoc />
	public override IEnumerable<Worksheet> Worksheets => worksheets;

	/// <inheritdoc />
	public override Worksheet? GetWorksheet(WorksheetIdentifier worksheet)
	{
		return worksheets.FirstOrDefault(sheet => string.Equals(sheet.Name, worksheet.Name,
			StringComparison.OrdinalIgnoreCase));
	}

	/// <inheritdoc />
	public override void Dispose()
	{
		// Nothing to release: the file was read whole and closed before the workbook was returned.
	}
}
