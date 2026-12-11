/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Documents
 * File: DocumentHandlers.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideGenerator.Application.Documents.Messages;
using SlideGenerator.Application.Documents.Ports;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Domain.Documents.Workbooks;

namespace SlideGenerator.Application.Documents.Handlers;

/// <summary>Handles <see cref="SummarizeWorkbook" />.</summary>
public sealed class SummarizeWorkbookHandler(IWorkbookService workbooks)
	: IRequestHandler<SummarizeWorkbook, WorkbookSummary>
{
	/// <inheritdoc />
	public async ValueTask<WorkbookSummary> Handle(SummarizeWorkbook request, CancellationToken ct)
	{
		return await workbooks.SummarizeWorkbookAsync(new WorkbookIdentifier(Path.GetFullPath(request.Path)), ct: ct)
			.ConfigureAwait(false);
	}
}

/// <summary>Handles <see cref="SummarizePresentation" />.</summary>
public sealed class SummarizePresentationHandler(IPresentationService presentations)
	: IRequestHandler<SummarizePresentation, PresentationSummary>
{
	/// <inheritdoc />
	public async ValueTask<PresentationSummary> Handle(SummarizePresentation request, CancellationToken ct)
	{
		return await presentations
			.SummarizePresentationAsync(new PresentationIdentifier(Path.GetFullPath(request.Path)), ct)
			.ConfigureAwait(false);
	}
}

/// <summary>Handles <see cref="RenderSlidePreview" />.</summary>
public sealed class RenderSlidePreviewHandler(IPresentationService presentations)
	: IRequestHandler<RenderSlidePreview, string?>
{
	/// <inheritdoc />
	public async ValueTask<string?> Handle(RenderSlidePreview request, CancellationToken ct)
	{
		using var presentation = await presentations
			.OpenPresentationReadOnlyAsync(new PresentationIdentifier(Path.GetFullPath(request.Path)), ct)
			.ConfigureAwait(false);
		return presentation.Slides.ElementAtOrDefault(request.Slide - 1)?.GetPreview();
	}
}
