/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller
 * File: DocumentRoutes.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideFiller.Application.Documents.Messages;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Protocol.Contract;
using SlidePreview = SlideFiller.Protocol.Contract.SlidePreview;
using WorkbookIdentifier = SlideFiller.Domain.Documents.Workbooks.WorkbookIdentifier;

namespace SlideFiller.Server.Routes;

/// <summary>The requests that read documents for the form.</summary>
internal static class DocumentRoutes
{
	public static void Add(Router router, ISender sender)
	{
		router.On<WorkbookFile, WorkbookSummary>("document.workbook.summarize", file =>
		{
			var message = new SummarizeWorkbook(Paths.Workbook(file));
			return () => sender.Send(message).AsTask();
		});
		router.On<RowsQuery, RowPreview>("document.workbook.previewRows", query =>
		{
			var message = new PreviewRows(Paths.Workbook(query.Workbook), query.Worksheet,
				GenerationRoutes.Translate(query.RowFilter));
			return () => sender.Send(message).AsTask();
		});
		router.On<PresentationPath, PresentationSummary>("document.presentation.summarize", query =>
		{
			var message = new SummarizePresentation(Paths.Template(query.Path));
			return () => sender.Send(message).AsTask();
		});
		router.On<SlidesQuery, IReadOnlyList<SlidePreview>>("document.presentation.previewSlides", query =>
		{
			var message = new RenderSlidePreviews(Paths.Template(query.Path),
				[.. query.Slides.Select(slide => new SlideIdentifier(slide))]);
			return async () =>
			[
				.. (await sender.Send(message).ConfigureAwait(false)).Select(preview => new SlidePreview(preview.Slide,
					preview.Path, preview.Error is null ? null : ProblemNames.ToWire(preview.Error)))
			];
		});
	}
}
