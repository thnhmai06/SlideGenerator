/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Documents.Tests
 * File: DocumentHandlerTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using NSubstitute;
using SlideGenerator.Application.Documents.Handlers;
using SlideGenerator.Application.Documents.Messages;
using SlideGenerator.Application.Documents.Ports;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Domain.Documents.Workbooks;
using Xunit;

namespace SlideGenerator.Application.Documents.Tests;

/// <summary>Tests of the document message handlers over mocked services.</summary>
public sealed class DocumentHandlerTests
{
	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	/// <summary>The workbook identifier reaches the service unchanged.</summary>
	[Fact]
	public async Task Handle_SummarizeWorkbook_PassesIdentifierToService()
	{
		var service = Substitute.For<IWorkbookService>();
		var summary = new WorkbookSummary(new WorkbookIdentifier("data.xlsx"), []);
		service.SummarizeWorkbookAsync(new WorkbookIdentifier("data.xlsx"), Arg.Any<bool>(), Ct)
			.Returns(summary);

		var result =
			await new SummarizeWorkbookHandler(service).Handle(
				new SummarizeWorkbook(new WorkbookIdentifier("data.xlsx")), Ct);

		result.Should().BeSameAs(summary);
	}

	/// <summary>The presentation identifier reaches the service unchanged.</summary>
	[Fact]
	public async Task Handle_SummarizePresentation_PassesIdentifierToService()
	{
		var service = Substitute.For<IPresentationService>();
		var summary = new PresentationSummary(new PresentationIdentifier("deck.pptx"), []);
		service.SummarizePresentationAsync(new PresentationIdentifier("deck.pptx"), Ct)
			.Returns(summary);

		var result =
			await new SummarizePresentationHandler(service).Handle(
				new SummarizePresentation(new PresentationIdentifier("deck.pptx")), Ct);

		result.Should().BeSameAs(summary);
	}

	/// <summary>The presentation and the slides reach the renderer unchanged.</summary>
	[Fact]
	public async Task Handle_RenderSlidePreviews_PassesTheSlidesToTheRenderer()
	{
		var presentation = new PresentationIdentifier("deck.pptx");
		SlideIdentifier[] slides = [new(2), new(1)];
		SlidePreview[] previews = [new(slides[0], "2.png", null), new(slides[1], null, "why")];
		var renderer = Substitute.For<ISlideRenderer>();
		renderer.RenderAsync(presentation, slides, Ct).Returns(previews);

		var result = await new RenderSlidePreviewsHandler(renderer).Handle(
			new RenderSlidePreviews(presentation, slides), Ct);

		result.Should().BeSameAs(previews);
	}
}
