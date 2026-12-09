/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents
 * File: SfWorksheet.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SyncfusionWorksheet = Syncfusion.XlsIO.IWorksheet;

using SlideGenerator.Domain.Documents.Workbooks;

using Worksheet = SlideGenerator.Domain.Documents.Workbooks.Worksheet;

namespace SlideGenerator.Infrastructure.Documents.Workbooks;

internal sealed class SfWorksheet(SyncfusionWorksheet worksheet) : Worksheet
{
    public override WorksheetIdentifier Identifier => new(Name);
    public override string Name => worksheet.Name;

    public override int RowCount
    {
        get
        {
            var used = worksheet.UsedRange;
            if (!HasData(used)) return 0;
            return used!.LastRow - used.Row + 1;
        }
    }

    public override int ColumnCount
    {
        get
        {
            var used = worksheet.UsedRange;
            if (!HasData(used)) return 0;
            return used!.LastColumn - used.Column + 1;
        }
    }

    public override string GetCell(int row, int col)
    {
        return worksheet.Range[row, col].DisplayText ?? string.Empty;
    }

    public override IReadOnlyList<string> GetRow(int rowIndex)
    {
        var used = worksheet.UsedRange;
        if (!HasData(used) || rowIndex < 1) return [];

        var cols = used!.LastColumn - used.Column + 1;
        var dataRowAbsolute = used.Row + rowIndex - 1;
        var result = new List<string>(cols);

        for (var col = 0; col < cols; col++)
        {
            var absCol = used.Column + col;
            result.Add(worksheet.Range[dataRowAbsolute, absCol]?.DisplayText ?? string.Empty);
        }

        return result;
    }

    public override void SetCell(int row, int col, string value)
    {
        worksheet.Range[row, col].Text = value;
    }

    /// <summary>
    ///     Whether the used range holds data. Syncfusion returns a 0-row/0-column range for an untouched sheet and a
    ///     1×1 range with empty text for a sheet whose only cell was written then cleared; both read as empty because
    ///     a single empty cell is indistinguishable from a sheet with no data.
    /// </summary>
    /// <param name="used">The worksheet's used range, or null when Syncfusion reports none.</param>
    /// <returns><c>true</c> when the range contains at least one meaningful cell; otherwise <c>false</c>.</returns>
    private static bool HasData(Syncfusion.XlsIO.IRange? used)
    {
        return used is not null
               && used.LastRow >= used.Row
               && used.LastColumn >= used.Column
               && (used.LastRow > used.Row
                   || used.LastColumn > used.Column
                   || !string.IsNullOrEmpty(used.DisplayText));
    }
}
