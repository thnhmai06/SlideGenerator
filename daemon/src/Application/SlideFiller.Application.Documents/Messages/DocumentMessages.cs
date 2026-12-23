/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Documents
 * File: DocumentMessages.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideFiller.Application.Documents.Ports;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;

namespace SlideFiller.Application.Documents.Messages;

/// <summary>Describes a workbook: its worksheets, their headers and record counts.</summary>
/// <param name="Workbook">The workbook file.</param>
public sealed record SummarizeWorkbook(WorkbookIdentifier Workbook) : IRequest<WorkbookSummary>;

/// <summary>Gets the first records of a worksheet that a filter keeps.</summary>
/// <param name="Workbook">The workbook file.</param>
/// <param name="Worksheet">The name of the worksheet.</param>
/// <param name="RowFilter">Which records to keep.</param>
public sealed record PreviewRows(WorkbookIdentifier Workbook, string Worksheet, RowFilter RowFilter)
	: IRequest<RowPreview>;

/// <summary>Describes a presentation: its slides and their shapes.</summary>
/// <param name="Presentation">The presentation file.</param>
public sealed record SummarizePresentation(PresentationIdentifier Presentation) : IRequest<PresentationSummary>;

/// <summary>Renders previews of slides of a presentation; returns the picture, or why there is none, for each slide.</summary>
/// <param name="Presentation">Identifies the presentation.</param>
/// <param name="Slides">The slides to render.</param>
public sealed record RenderSlidePreviews(PresentationIdentifier Presentation, IReadOnlyList<SlideIdentifier> Slides)
	: IRequest<IReadOnlyList<SlidePreview>>;