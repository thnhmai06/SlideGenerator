/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Documents
 * File: Workbook.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Domain.Documents.Workbooks;

/// <summary>A workbook, as a reader sees it. Disposing releases the underlying document.</summary>
public abstract class ReadOnlyWorkbook : IDisposable
{
    /// <summary>Gets the identifier the workbook was opened with.</summary>
    public abstract WorkbookIdentifier Identifier { get; }

    /// <summary>Gets the worksheets in order.</summary>
    public IEnumerable<ReadOnlyWorksheet> Worksheets => ReadOnlyWorksheets;

    /// <summary>Gets the worksheets to expose through <see cref="Worksheets" />.</summary>
    protected abstract IEnumerable<ReadOnlyWorksheet> ReadOnlyWorksheets { get; }

    /// <summary>Returns the worksheet named <paramref name="name" />, or <see langword="null" /> when there is none.</summary>
    public ReadOnlyWorksheet? GetWorksheet(string name) => FindReadOnlyWorksheet(name);

    /// <summary>Finds the worksheet to expose through <see cref="GetWorksheet" />.</summary>
    protected abstract ReadOnlyWorksheet? FindReadOnlyWorksheet(string name);

    /// <inheritdoc />
    public abstract void Dispose();
}

/// <summary>A workbook whose worksheets can be changed.</summary>
public abstract class Workbook : ReadOnlyWorkbook
{
    /// <summary>Gets the worksheets in order.</summary>
    public new abstract IEnumerable<Worksheet> Worksheets { get; }

    /// <summary>Returns the worksheet named <paramref name="name" />, or <see langword="null" /> when there is none.</summary>
    public new abstract Worksheet? GetWorksheet(string name);

    /// <inheritdoc />
    protected sealed override IEnumerable<ReadOnlyWorksheet> ReadOnlyWorksheets => Worksheets;

    /// <inheritdoc />
    protected sealed override ReadOnlyWorksheet? FindReadOnlyWorksheet(string name) => GetWorksheet(name);
}
