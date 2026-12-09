/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Documents
 * File: Worksheet.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Domain.Documents.Workbooks;

/// <summary>A worksheet, as a reader sees it.</summary>
public abstract class ReadOnlyWorksheet
{
    /// <summary>Gets the identifier of the worksheet.</summary>
    public abstract WorksheetIdentifier Identifier { get; }

    /// <summary>Gets the name of the worksheet.</summary>
    public abstract string Name { get; }

    /// <summary>Gets the number of rows in the used range.</summary>
    public abstract int RowCount { get; }

    /// <summary>Gets the number of columns in the used range.</summary>
    public abstract int ColumnCount { get; }

    /// <summary>Returns the text of the cell at <paramref name="row" />, <paramref name="col" />.</summary>
    public abstract string GetCell(int row, int col);

    /// <summary>Returns the cell texts of the row at <paramref name="rowIndex" />.</summary>
    public abstract IReadOnlyList<string> GetRow(int rowIndex);
}

/// <summary>A worksheet whose cells can be changed.</summary>
public abstract class Worksheet : ReadOnlyWorksheet
{
    /// <summary>Sets the text of the cell at <paramref name="row" />, <paramref name="col" />.</summary>
    public abstract void SetCell(int row, int col, string value);
}
