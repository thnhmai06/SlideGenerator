/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Documents
 * File: DocumentMessages.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Domain.Documents.Workbooks;

namespace SlideGenerator.Application.Documents.Messages;

/// <summary>Describes a workbook: its worksheets, headers and preview rows.</summary>
/// <param name="Workbook">The workbook file.</param>
public sealed record SummarizeWorkbook(WorkbookIdentifier Workbook) : IRequest<WorkbookSummary>;

/// <summary>Describes a presentation: its slides and their shapes.</summary>
/// <param name="Presentation">The presentation file.</param>
public sealed record SummarizePresentation(PresentationIdentifier Presentation) : IRequest<PresentationSummary>;

/// <summary>Renders one slide to a PNG; the result is its path, or <see langword="null" /> when it cannot be rendered.</summary>
/// <param name="Presentation">The presentation file.</param>
/// <param name="Slide">The slide to render.</param>
public sealed record RenderSlidePreview(PresentationIdentifier Presentation, SlideIdentifier Slide) : IRequest<string?>;
