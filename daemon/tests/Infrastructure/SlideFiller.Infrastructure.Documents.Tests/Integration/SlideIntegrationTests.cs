/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents.Tests
 * File: SlideIntegrationTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using A = DocumentFormat.OpenXml.Drawing;
using DocumentFormat.OpenXml.Packaging;
using P = DocumentFormat.OpenXml.Presentation;
using FluentAssertions;
using SlideFiller.Application.Documents.Ports;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Infrastructure.Documents.Services;
using Xunit;
using MustacheEngine = SlideFiller.Infrastructure.Documents.Services.MustacheEngine;

namespace SlideFiller.Infrastructure.Documents.Tests.Integration;

/// <summary>
///     Integration tests for <see cref="ReadOnlySlide" /> equality
///     and <see cref="ReadOnlyPresentation.IsWriteProtected" />.
/// </summary>
[Trait("Category", "Integration")]
public sealed class SlideIntegrationTests
{
	private static readonly string TemplatePath = Path.Combine("fixtures", "data", "Template.pptx");
	private readonly OpenXmlPresentationService _opener = new(new MustacheEngine());

	/// <summary>
	///     Verifies that <see cref="IPresentationService.SummarizePresentationAsync" /> describes every slide of a
	///     real presentation and closes it again.
	/// </summary>
	[Fact]
	public async Task SummarizePresentationAsync_RealPresentation_DescribesEverySlide()
	{
		var summary = (await _opener.SummarizePresentationAsync(
			new PresentationIdentifier(TemplatePath), TestContext.Current.CancellationToken)).Require();
		using var pres = (await _opener.OpenPresentationReadOnlyAsync(
			new PresentationIdentifier(TemplatePath), TestContext.Current.CancellationToken)).Require();
		summary.Slides.Should().HaveCount(pres.SlideCount);
		summary.Slides.Select(slide => slide.Slide).Should().Equal(Enumerable.Range(1, pres.SlideCount));
	}

	/// <summary>The shapes that can take a picture are listed from back to front, as the file draws them.</summary>
	[Theory]
	[InlineData("Template.pptx")]
	[InlineData("Layouts.pptx")]
	public async Task SummarizePresentationAsync_RealPresentation_ListsPictureShapesBackToFront(string name)
	{
		var path = Path.Combine("fixtures", "data", name);

		var summary = (await _opener.SummarizePresentationAsync(new PresentationIdentifier(path),
			TestContext.Current.CancellationToken)).Require();

		// PowerPoint draws the shape tree in document order; a filled shape holds its picture under itself.
		using var file = PresentationDocument.Open(path, false);
		var drawn = file.PresentationPart!.Presentation!.SlideIdList!.Elements<P.SlideId>().Select(id =>
			((SlidePart)file.PresentationPart.GetPartById(id.RelationshipId!)).Slide!.CommonSlideData!.ShapeTree!
			.Descendants()
			.Where(element => element is P.Picture || (element is P.Shape shape &&
				shape.ShapeProperties?.GetFirstChild<A.BlipFill>() is not null))
			.Select(element => element.FirstChild!.GetFirstChild<P.NonVisualDrawingProperties>()!.Name!.Value));
		summary.Slides.Select(slide => slide.Shapes.Select(shape => shape.Name))
			.Should().BeEquivalentTo(drawn, options => options.WithStrictOrdering());
		summary.Slides.SelectMany(slide => slide.Shapes).Should()
			.NotBeEmpty().And.OnlyContain(shape => shape.Width > 0 && shape.Height > 0);
	}

	/// <summary>
	///     Verifies that
	///     <see cref="ReReadOnlySlideSlide.ReadOnlySlide)" />
	///     returns <see langword="true" /> when the same slide is compared with itself (deterministic equality).
	/// </summary>
	[Fact]
	public async Task Equals_SameSlide_ReturnsTrue()
	{
		using var pres = (await _opener.OpenPresentationReadOnlyAsync(
			new PresentationIdentifier(TemplatePath), TestContext.Current.CancellationToken)).Require();
		var slide = pres.Slides.First();

		slide.Equals(slide).Should().BeTrue();
	}

	/// <summary>
	///     Verifies that
	///     <see cref="ReReadOnlySlideSlide.ReadOnlySlide)" />
	///     returns <see langword="false" /> when compared against <see langword="null" />.
	/// </summary>
	[Fact]
	public async Task Equals_NullOther_ReturnsFalse()
	{
		using var pres = (await _opener.OpenPresentationReadOnlyAsync(new PresentationIdentifier(TemplatePath),
			TestContext.Current.CancellationToken)).Require();
		var slide = pres.Slides.First();

		slide.Equals(null).Should().BeFalse();
	}

	/// <summary>
	///     Verifies that <see cref="ReadOnlyPresentation.IsWriteProtected" />
	///     returns <see langword="false" /> for the unprotected <c>Template.pptx</c> fixture.
	/// </summary>
	[Fact]
	public async Task IsWriteProtected_UnprotectedPresentation_ReturnsFalse()
	{
		using var pres = (await _opener.OpenPresentationReadOnlyAsync(new PresentationIdentifier(TemplatePath),
			TestContext.Current.CancellationToken)).Require();
		pres.IsWriteProtected.Should().BeFalse();
	}

	/// <summary>
	///     Every slide keeps its own pictures, however often the presentation is saved while slides are added.
	/// </summary>
	[Fact]
	public async Task Save_RepeatedWhileAddingSlides_KeepsThePicturesOfEverySlide()
	{
		var ct = TestContext.Current.CancellationToken;
		var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.pptx");
		File.Copy(TemplatePath, path);
		try
		{
			using var template =
				(await _opener.OpenPresentationReadOnlyAsync(new PresentationIdentifier(TemplatePath), ct)).Require();
			using (var output = (await _opener.OpenPresentationAsync(new PresentationIdentifier(path), ct)).Require())
			{
				while (output.SlideCount > 0) output.RemoveSlideAt(0);
				for (var i = 0; i < 4; i++)
				{
					output.AddSlide(template.Slides.First());
					if (i % 2 == 1) output.Save(path);
				}
			}

			using var saved = (await _opener.OpenPresentationReadOnlyAsync(new PresentationIdentifier(path), ct)).Require();
			var expected = PictureSizes(template.Slides.First());
			expected.Should().HaveCount(2);
			saved.Slides.Should().HaveCount(4);
			foreach (var slide in saved.Slides) PictureSizes(slide).Should().Equal(expected);
		}
		finally
		{
			File.Delete(path);
		}
	}

	private static List<long?> PictureSizes(ReadOnlySlide slide)
	{
		return slide.Shapes.Where(shape => shape.HasImage).Select(shape =>
		{
			using var image = shape.OpenImage();
			return image?.Length;
		}).ToList();
	}
}