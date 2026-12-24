/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Documents
 * File: IWorkbookService.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Shared;

namespace SlideFiller.Application.Documents.Ports;

/// <summary>
///     Defines the contract for opening and summarizing Excel workbooks.
///     Hides the spreadsheet library from callers.
/// </summary>
public interface IWorkbookService
{
	/// <summary>Opens a workbook for reading. The file is read whole and closed before this returns.</summary>
	/// <param name="identifier">The workbook to open.</param>
	/// <param name="ct">Token to cancel the opening.</param>
	/// <returns>The workbook, or a <see cref="WorkbookProblem" /> when the file cannot be used.</returns>
	Task<Result<Workbook>> OpenWorkbookAsync(WorkbookIdentifier identifier, CancellationToken ct = default);

	/// <summary>Describes a workbook.</summary>
	/// <param name="identifier">The workbook to describe.</param>
	/// <param name="ct">Token to cancel the opening.</param>
	/// <returns>The summary, or a <see cref="WorkbookProblem" /> when the file cannot be used.</returns>
	Task<Result<WorkbookSummary>> SummarizeWorkbookAsync(WorkbookIdentifier identifier,
		CancellationToken ct = default);

	/// <summary>Gets the first records of a worksheet that a filter keeps.</summary>
	/// <param name="identifier">The workbook that holds the worksheet.</param>
	/// <param name="worksheet">The name of the worksheet.</param>
	/// <param name="filter">Which records to keep.</param>
	/// <param name="ct">Token to cancel the opening.</param>
	/// <returns>
	///     The records, or a <see cref="WorkbookProblem" /> or <see cref="WorksheetProblem" /> when they cannot be had.
	/// </returns>
	Task<Result<RowPreview>> PreviewRowsAsync(WorkbookIdentifier identifier, string worksheet, RowFilter filter,
		CancellationToken ct = default);
}
