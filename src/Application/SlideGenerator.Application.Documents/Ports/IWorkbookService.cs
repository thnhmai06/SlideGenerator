/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Documents
 * File: IWorkbookService.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Domain.Documents.Workbooks;

namespace SlideGenerator.Application.Documents.Ports;

/// <summary>
///     Defines the contract for opening and summarizing Excel workbooks.
///     Hides the Syncfusion <c>ExcelEngine</c> lifecycle from callers.
/// </summary>
public interface IWorkbookService
{
	/// <summary>
	///     Opens a workbook in <b>read-write</b> mode asynchronously.
	/// </summary>
	/// <param name="identifier">The workbook to open.</param>
	/// <param name="ct">Token to cancel the opening.</param>
	/// <returns>A handle wrapping the opened workbook.</returns>
	/// <exception cref="System.IO.FileNotFoundException">If the workbook file does not exist.</exception>
	/// <exception cref="System.IO.IOException">If another program keeps the file locked.</exception>
	/// <exception cref="OperationCanceledException">If <paramref name="ct" /> is canceled.</exception>
	Task<Workbook> OpenWorkbookAsync(WorkbookIdentifier identifier, CancellationToken ct = default);

	/// <summary>
	///     Opens a workbook in <b>read</b> mode asynchronously.
	/// </summary>
	/// <param name="identifier">The workbook to open.</param>
	/// <param name="ct">Token to cancel the opening.</param>
	/// <returns>A handle wrapping the opened workbook.</returns>
	/// <exception cref="System.IO.FileNotFoundException">If the workbook file does not exist.</exception>
	/// <exception cref="System.IO.IOException">If another program keeps the file locked.</exception>
	/// <exception cref="OperationCanceledException">If <paramref name="ct" /> is canceled.</exception>
	Task<ReadOnlyWorkbook> OpenWorkbookReadOnlyAsync(WorkbookIdentifier identifier, CancellationToken ct = default);

	/// <summary>
	///     Describes a workbook, opening it only for the time it takes and closing it before returning.
	/// </summary>
	/// <param name="identifier">The workbook to describe.</param>
	/// <param name="getPreview">Whether to read the preview rows of each worksheet.</param>
	/// <param name="ct">Token to cancel the opening.</param>
	/// <exception cref="System.IO.FileNotFoundException">If the workbook file does not exist.</exception>
	/// <exception cref="System.IO.IOException">If another program keeps the file locked.</exception>
	/// <exception cref="OperationCanceledException">If <paramref name="ct" /> is canceled.</exception>
	Task<WorkbookSummary> SummarizeWorkbookAsync(WorkbookIdentifier identifier, bool getPreview = true,
		CancellationToken ct = default);
}