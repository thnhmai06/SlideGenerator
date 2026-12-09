/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Document
 * File: Workbook.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Syncfusion.XlsIO;
using SyncfusionWorkbook = Syncfusion.XlsIO.IWorkbook;

using IWorkbook = SlideGenerator.Application.Documents.Workbooks.IWorkbook;
using IWorksheet = SlideGenerator.Application.Documents.Workbooks.IWorksheet;
using SlideGenerator.Application.Documents.Workbooks;
using SlideGenerator.Domain.Documents.Workbooks;
using SlideGenerator.Infrastructure.Documents;

namespace SlideGenerator.Infrastructure.Documents.Workbooks;

/// <summary>
///     Wraps a Syncfusion IWorkbook together with the ExcelEngine that created it and its FileStream,
///     so all three are released together.
/// </summary>
internal sealed class SfWorkbook(
    SyncfusionWorkbook value,
    ExcelEngine engine,
    WorkbookIdentifier identifier,
    FileStream? fileStream = null) : IWorkbook
{
    public WorkbookIdentifier Identifier { get; } = identifier;

    public IEnumerable<IWorksheet> Worksheets
    {
        get { return value.Worksheets.Select(worksheet => new SfWorksheet(worksheet)); }
    }

    public IWorksheet? GetWorksheet(string name)
    {
        var ws = value.Worksheets[name];
        return ws != null ? new SfWorksheet(ws) : null;
    }

    /// <summary>
    ///     Saves the workbook to its original location.
    /// </summary>
    public void Save()
    {
        switch (Identifier.GetBookType())
        {
            case WorkbookType.Csv:
            case WorkbookType.Tsv:
                if (fileStream == null)
                    value.SaveAs(Identifier.BookPath, Identifier.Separator);
                else
                    value.SaveAs(fileStream, Identifier.Separator);
                break;

            case WorkbookType.Xls:
            case WorkbookType.Xlsx:
            case WorkbookType.Xltx:
            case WorkbookType.Ods:
            default:
                if (fileStream == null)
                    value.SaveAs(Identifier.BookPath);
                else
                    value.SaveAs(fileStream);
                break;
        }
    }

    /// <summary>
    ///     Closes the workbook, then disposes its engine and any underlying file stream.
    /// </summary>
    public void Dispose()
    {
        try
        {
            value.Close();
        }
        finally
        {
            engine.Dispose();
            fileStream?.Dispose();
        }
    }
}
