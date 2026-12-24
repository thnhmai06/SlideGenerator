/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Documents
 * File: DocumentHandlers.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideFiller.Application.Documents.Messages;
using SlideFiller.Application.Documents.Ports;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;

namespace SlideFiller.Application.Documents.Handlers;

/// <summary>Handles <see cref="SummarizeWorkbook" />.</summary>
public sealed class SummarizeWorkbookHandler(IWorkbookService workbooks)
	: IRequestHandler<SummarizeWorkbook, WorkbookSummary>
{
	/// <inheritdoc />
	public async ValueTask<WorkbookSummary> Handle(SummarizeWorkbook request, CancellationToken ct)
	{
		var summary = await workbooks.SummarizeWorkbookAsync(request.Workbook, ct).ConfigureAwait(false);
		return summary.Require();
	}
}

/// <summary>Handles <see cref="PreviewRows" />.</summary>
public sealed class PreviewRowsHandler(IWorkbookService workbooks) : IRequestHandler<PreviewRows, RowPreview>
{
	/// <inheritdoc />
	public async ValueTask<RowPreview> Handle(PreviewRows request, CancellationToken ct)
	{
		var preview = await workbooks
			.PreviewRowsAsync(request.Workbook, request.Worksheet, request.RowFilter, ct)
			.ConfigureAwait(false);
		return preview.Require();
	}
}

/// <summary>Handles <see cref="SummarizePresentation" />.</summary>
public sealed class SummarizePresentationHandler(IPresentationService presentations)
	: IRequestHandler<SummarizePresentation, PresentationSummary>
{
	/// <inheritdoc />
	public async ValueTask<PresentationSummary> Handle(SummarizePresentation request, CancellationToken ct)
	{
		var summary = await presentations.SummarizePresentationAsync(request.Presentation, ct).ConfigureAwait(false);
		return summary.Require();
	}
}

/// <summary>Handles <see cref="RenderSlidePreviews" />.</summary>
public sealed class RenderSlidePreviewsHandler(ISlideRenderer renderer)
	: IRequestHandler<RenderSlidePreviews, IReadOnlyList<SlidePreview>>
{
	/// <inheritdoc />
	public async ValueTask<IReadOnlyList<SlidePreview>> Handle(RenderSlidePreviews request, CancellationToken ct)
	{
		var previews = await renderer.RenderAsync(request.Presentation, request.Slides, ct).ConfigureAwait(false);
		return previews.Require();
	}
}