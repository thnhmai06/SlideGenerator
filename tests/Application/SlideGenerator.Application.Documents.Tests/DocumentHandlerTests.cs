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

	/// <summary>The preview of the 1-based slide is rendered, and the presentation is closed afterwards.</summary>
	[Fact]
	public async Task Handle_RenderSlidePreview_RendersTheRequestedSlideAndDisposes()
	{
		var first = Substitute.For<Slide>();
		var second = Substitute.For<Slide>();
		second.GetPreview().Returns("second.png");
		var presentation = Substitute.For<Presentation>();
		presentation.Slides.Returns([first, second]);
		var service = Substitute.For<IPresentationService>();
		service.OpenPresentationReadOnlyAsync(new PresentationIdentifier("deck.pptx"), Ct)
			.Returns(presentation);

		var result = await new RenderSlidePreviewHandler(service).Handle(
			new RenderSlidePreview(new PresentationIdentifier("deck.pptx"), new SlideIdentifier(2)), Ct);

		result.Should().Be("second.png");
		first.DidNotReceive().GetPreview();
		presentation.Received(1).Dispose();
	}

	/// <summary>A slide number past the end renders nothing.</summary>
	[Fact]
	public async Task Handle_RenderSlidePreview_SlideOutOfRange_ReturnsNull()
	{
		var presentation = Substitute.For<Presentation>();
		presentation.Slides.Returns([]);
		var service = Substitute.For<IPresentationService>();
		service.OpenPresentationReadOnlyAsync(Arg.Any<PresentationIdentifier>(), Ct).Returns(presentation);

		(await new RenderSlidePreviewHandler(service).Handle(
				new RenderSlidePreview(new PresentationIdentifier("deck.pptx"), new SlideIdentifier(3)), Ct))
			.Should().BeNull();
	}
}