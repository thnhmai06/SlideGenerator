/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Protocol
 * File: Requests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */


namespace SlideFiller.Protocol.Contract;

/// <summary>A body without fields: <c>{}</c>.</summary>
public sealed record Empty;

/// <summary>The runs a command is for.</summary>
public sealed record RunIds(IReadOnlyList<string> Runs);

/// <summary>The worksheets a command is for.</summary>
public sealed record WorksheetRefs(IReadOnlyList<WorksheetRef> Worksheets);

/// <summary>Runs to move together.</summary>
/// <param name="Before">The run they go before; <c>null</c> for the end.</param>
public sealed record RunMove(IReadOnlyList<string> Runs, string? Before);

/// <summary>Worksheets of one run to move together.</summary>
/// <param name="Before">The worksheet they go before; <c>null</c> for the end.</param>
public sealed record WorksheetMove(string Run, IReadOnlyList<WorksheetName> Worksheets, WorksheetName? Before);

/// <summary>The rows of a worksheet to look at.</summary>
public sealed record RowsQuery(WorkbookFile Workbook, string Worksheet, RowFilter RowFilter);

/// <summary>A template to read.</summary>
public sealed record TemplatePath(string Path);

/// <summary>Slides of a template to draw.</summary>
public sealed record SlidesQuery(string Path, IReadOnlyList<int> Slides);
