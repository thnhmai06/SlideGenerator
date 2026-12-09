/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Document
 * File: WorkbookOpener.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Syncfusion.XlsIO;
using IWorkbook = SlideGenerator.Application.Documents.Workbooks.IWorkbook;

using SlideGenerator.Application.Documents.Workbooks;
using SlideGenerator.Domain.Documents.Workbooks;
using SlideGenerator.Infrastructure.Documents;
using SlideGenerator.Shared;

namespace SlideGenerator.Infrastructure.Documents.Workbooks;

/// <summary>
///     Syncfusion implementation of <see cref="IWorkbookOpener" />.
///     Creates one <c>ExcelEngine</c> per opened workbook, because the engine's workbook collection is not
///     thread-safe and jobs open workbooks concurrently; the engine is released with the workbook.
/// </summary>
internal sealed class SfWorkbookOpener : IWorkbookOpener
{
    /// <inheritdoc />
    public async Task<IWorkbook> OpenWorkbookAsync(WorkbookIdentifier identifier, CancellationToken ct = default)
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

            await FileAccessHelper.WaitForFileChangeAsync(identifier.BookPath, ct).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyWorkbook> OpenWorkbookReadOnlyAsync(WorkbookIdentifier identifier,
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

            await FileAccessHelper.WaitForFileChangeAsync(identifier.BookPath, ct).ConfigureAwait(false);
        }
    }

    private SfWorkbook CreateWorkbookInstance(WorkbookIdentifier identifier)
    {
        // One engine per workbook: ExcelEngine's workbook collection is not thread-safe.
        var engine = new ExcelEngine();
        try
        {
            Syncfusion.XlsIO.IWorkbook workbook;

            switch (identifier.GetBookType())
            {
                case WorkbookType.Csv:
                case WorkbookType.Tsv:
                    workbook = engine.Excel.Workbooks.Open(identifier.BookPath, identifier.Separator);
                    break;

                case WorkbookType.Xls:
                case WorkbookType.Xlsx:
                case WorkbookType.Xltx:
                case WorkbookType.Ods:
                default:
                    workbook = engine.Excel.Workbooks.Open(
                        identifier.BookPath, ExcelParseOptions.Default,
                        false, identifier.BookPassword);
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
            Syncfusion.XlsIO.IWorkbook workbook;

            switch (identifier.GetBookType())
            {
                case WorkbookType.Csv:
                case WorkbookType.Tsv:
                    fileStream = new FileStream(
                        identifier.BookPath, FileMode.Open,
                        FileAccess.Read, FileShare.ReadWrite);
                    workbook = engine.Excel.Workbooks.Open(fileStream, identifier.Separator);
                    break;

                case WorkbookType.Xls:
                case WorkbookType.Xlsx:
                case WorkbookType.Xltx:
                case WorkbookType.Ods:
                default:
                    workbook = engine.Excel.Workbooks.Open(
                        identifier.BookPath, ExcelParseOptions.Default,
                        true, identifier.BookPassword);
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
