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

	/// <summary>A workbook path is made absolute before it reaches the service.</summary>
	[Fact]
	public async Task Handle_SummarizeWorkbook_AsksServiceWithAbsolutePath()
	{
		var service = Substitute.For<IWorkbookService>();
		var summary = new WorkbookSummary(new WorkbookIdentifier(Path.GetFullPath("data.xlsx")), []);
		service.SummarizeWorkbookAsync(new WorkbookIdentifier(Path.GetFullPath("data.xlsx")), Arg.Any<bool>(), Ct)
			.Returns(summary);

		var result = await new SummarizeWorkbookHandler(service).Handle(new SummarizeWorkbook("data.xlsx"), Ct);

		result.Should().BeSameAs(summary);
	}

	/// <summary>A presentation path is made absolute before it reaches the service.</summary>
	[Fact]
	public async Task Handle_SummarizePresentation_AsksServiceWithAbsolutePath()
	{
		var service = Substitute.For<IPresentationService>();
		var summary = new PresentationSummary(new PresentationIdentifier(Path.GetFullPath("deck.pptx")), []);
		service.SummarizePresentationAsync(new PresentationIdentifier(Path.GetFullPath("deck.pptx")), Ct)
			.Returns(summary);

		var result = await new SummarizePresentationHandler(service).Handle(new SummarizePresentation("deck.pptx"), Ct);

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
		service.OpenPresentationReadOnlyAsync(new PresentationIdentifier(Path.GetFullPath("deck.pptx")), Ct)
			.Returns(presentation);

		var result = await new RenderSlidePreviewHandler(service).Handle(new RenderSlidePreview("deck.pptx", 2), Ct);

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

		(await new RenderSlidePreviewHandler(service).Handle(new RenderSlidePreview("deck.pptx", 3), Ct))
			.Should().BeNull();
	}
}
