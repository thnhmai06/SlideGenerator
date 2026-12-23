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

using System.Text.Json.Serialization;

namespace SlideFiller.Protocol.Contract;

/// <summary>A body without fields: <c>{}</c>.</summary>
public sealed record Empty;

/// <summary>The runs a command is for.</summary>
public sealed record WorkflowIds(IReadOnlyList<string> Workflows);

/// <summary>The files a command is for.</summary>
public sealed record JobRefs(IReadOnlyList<JobRef> Jobs);

/// <summary>Runs to move together.</summary>
/// <param name="Before">The run they go before; <c>null</c> for the end.</param>
public sealed record WorkflowMove(IReadOnlyList<string> Workflows, string? Before);

/// <summary>Files of one run to move together.</summary>
/// <param name="Before">The file they go before; <c>null</c> for the end.</param>
public sealed record JobMove(string Workflow, IReadOnlyList<string> Jobs, string? Before);

/// <summary>The rows of a worksheet to look at.</summary>
public sealed record RowsQuery(WorkbookFile Workbook, string Worksheet, RowFilter RowFilter);

/// <summary>A presentation to read.</summary>
public sealed record PresentationPath(string Path);

/// <summary>Slides of a presentation to draw.</summary>
public sealed record SlidesQuery(string Path, IReadOnlyList<int> Slides);
