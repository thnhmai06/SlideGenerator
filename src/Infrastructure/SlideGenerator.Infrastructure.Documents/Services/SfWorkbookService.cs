/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents
 * File: SfWorkbookService.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Documents.Ports;
using SlideGenerator.Domain.Documents.Workbooks;
using SlideGenerator.Infrastructure.Documents.Adapters.Workbooks;
using SlideGenerator.Shared;
using Syncfusion.XlsIO;
using Workbook = SlideGenerator.Domain.Documents.Workbooks.Workbook;

namespace SlideGenerator.Infrastructure.Documents.Services;

/// <summary>
///     Syncfusion implementation of <see cref="IWorkbookService" />.
///     Creates one <c>ExcelEngine</c> per opened workbook, because the engine's workbook collection is not
///     thread-safe and jobs open workbooks concurrently; the engine is released with the workbook.
/// </summary>
internal sealed class SfWorkbookService : IWorkbookService
{
	/// <inheritdoc />
	public async Task<Workbook> OpenWorkbookAsync(WorkbookIdentifier identifier, CancellationToken ct = default)
	{
		while (true)
		{
			ct.ThrowIfCancellationRequested();
			try
			{
				return CreateWorkbookInstance(identifier);
			}
			catch (IOException ex) when (FileAccessHelper.IsFileLockedException(ex))
			{
				_ = ex;
			}

			await FileAccessHelper.WaitForFileChangeAsync(identifier.Path, ct).ConfigureAwait(false);
		}
	}

	/// <inheritdoc />
	public async Task<ReadOnlyWorkbook> OpenWorkbookReadOnlyAsync(WorkbookIdentifier identifier,
		CancellationToken ct = default)
	{
		while (true)
		{
			ct.ThrowIfCancellationRequested();
			try
			{
				return CreateWorkbookReadOnlyInstance(identifier);
			}
			catch (IOException ex) when (FileAccessHelper.IsFileLockedException(ex))
			{
				_ = ex;
			}

			await FileAccessHelper.WaitForFileChangeAsync(identifier.Path, ct).ConfigureAwait(false);
		}
	}

	/// <inheritdoc />
	public async Task<WorkbookSummary> SummarizeWorkbookAsync(WorkbookIdentifier identifier, bool getPreview = true,
		CancellationToken ct = default)
	{
		if (!File.Exists(identifier.Path))
			throw new FileNotFoundException("Workbook not found.", identifier.Path);

		using var workbook = await OpenWorkbookReadOnlyAsync(identifier, ct).ConfigureAwait(false);
		return workbook.Summarize(getPreview);
	}

	private SfWorkbook CreateWorkbookInstance(WorkbookIdentifier identifier)
	{
		// One engine per workbook: ExcelEngine's workbook collection is not thread-safe.
		var engine = new ExcelEngine();
		try
		{
			IWorkbook workbook;

			switch (identifier.Type)
			{
				case WorkbookType.Csv:
				case WorkbookType.Tsv:
					workbook = engine.Excel.Workbooks.Open(identifier.Path, identifier.Separator);
					break;

				case WorkbookType.Xls:
				case WorkbookType.Xlsx:
				case WorkbookType.Xltx:
				case WorkbookType.Ods:
				default:
					workbook = engine.Excel.Workbooks.Open(
						identifier.Path, ExcelParseOptions.Default,
						false, identifier.Password);
					break;
			}

			return new SfWorkbook(workbook, engine, identifier);
		}
		catch
		{
			engine.Dispose();
			throw;
		}
	}

	private SfWorkbook CreateWorkbookReadOnlyInstance(WorkbookIdentifier identifier)
	{
		// One engine per workbook: ExcelEngine's workbook collection is not thread-safe.
		var engine = new ExcelEngine();
		FileStream? fileStream = null;

		try
		{
			IWorkbook workbook;

			switch (identifier.Type)
			{
				case WorkbookType.Csv:
				case WorkbookType.Tsv:
					fileStream = new FileStream(
						identifier.Path, FileMode.Open,
						FileAccess.Read, FileShare.ReadWrite);
					workbook = engine.Excel.Workbooks.Open(fileStream, identifier.Separator);
					break;

				case WorkbookType.Xls:
				case WorkbookType.Xlsx:
				case WorkbookType.Xltx:
				case WorkbookType.Ods:
				default:
					workbook = engine.Excel.Workbooks.Open(
						identifier.Path, ExcelParseOptions.Default,
						true, identifier.Password);
					break;
			}

			return new SfWorkbook(workbook, engine, identifier, fileStream);
		}
		catch
		{
			fileStream?.Dispose();
			engine.Dispose();
			throw;
		}
	}
}