/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents.Tests
 * File: SlideIntegrationTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideGenerator.Application.Documents.Ports;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Infrastructure.Documents.Services;
using Syncfusion.Licensing;
using Xunit;
using MustacheEngine = SlideGenerator.Infrastructure.Documents.Services.MustacheEngine;

namespace SlideGenerator.Infrastructure.Documents.Tests.Integration;

/// <summary>
///     Integration tests for <see cref="ReadOnlySlide" /> equality
///     and <see cref="ReadOnlyPresentation.IsWriteProtected" />.
///     Requires a valid Syncfusion license.
/// </summary>
[Trait("Category", "Integration")]
public sealed class SlideIntegrationTests
{
	private static readonly string TemplatePath = Path.Combine("fixtures", "data", "Template.pptx");
	private readonly SfPresentationService _opener = new(new MustacheEngine());

	/// <summary>Registers the Syncfusion license before each test.</summary>
	public SlideIntegrationTests()
	{
		SyncfusionLicenseProvider.RegisterLicense(SyncfusionLicense.Key);
	}

	/// <summary>
	///     Verifies that <see cref="ReadOnlySlide.GetPreview" /> stores a PNG file for a real presentation without
	///     throwing — regression test for a <see cref="NullReferenceException" /> that <c>FontSettings.GetFont</c>
	///     threw during layout when the presentation's font-fallback/substitution and <c>PresentationRenderer</c>
	///     were left unconfigured (see <c>SfPresentationService.ConfigureFontFallback</c>).
	/// </summary>
	[Fact]
	public async Task GetPreview_RealPresentation_StoresPngFileWithoutThrowing()
	{
		using var pres = await _opener.OpenPresentationReadOnlyAsync(
			new PresentationIdentifier(TemplatePath), TestContext.Current.CancellationToken);
		var slide = pres.Slides.First();
		var path = slide.GetPreview();
		path.Should().NotBeNull();
		File.ReadAllBytes(path!).Take(4).Should().Equal(0x89, 0x50, 0x4E, 0x47);
		slide.GetPreview().Should().Be(path, "a stored preview is reused, not rendered again");
	}

	/// <summary>
	///     Verifies that <see cref="IPresentationService.SummarizePresentationAsync" /> describes every slide of a
	///     real presentation and closes it again.
	/// </summary>
	[Fact]
	public async Task SummarizePresentationAsync_RealPresentation_DescribesEverySlide()
	{
		var summary = await _opener.SummarizePresentationAsync(
			new PresentationIdentifier(TemplatePath), TestContext.Current.CancellationToken);
		using var pres = await _opener.OpenPresentationReadOnlyAsync(
			new PresentationIdentifier(TemplatePath), TestContext.Current.CancellationToken);
		summary.Slides.Should().HaveCount(pres.SlideCount);
		summary.Slides.Select(slide => slide.Slide.Index).Should().Equal(Enumerable.Range(1, pres.SlideCount));
	}

	/// <summary>
	///     Verifies that
	///     <see cref="ReReadOnlySlideSlide.ReadOnlySlide)" />
	///     returns <see langword="true" /> when the same slide is compared with itself (deterministic equality).
	/// </summary>
	[Fact]
	public async Task Equals_SameSlide_ReturnsTrue()
	{
		using var pres = await _opener.OpenPresentationReadOnlyAsync(
			new PresentationIdentifier(TemplatePath), TestContext.Current.CancellationToken);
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
		using var pres = await _opener.OpenPresentationReadOnlyAsync(new PresentationIdentifier(TemplatePath),
			TestContext.Current.CancellationToken);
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
		using var pres = await _opener.OpenPresentationReadOnlyAsync(new PresentationIdentifier(TemplatePath),
			TestContext.Current.CancellationToken);
		pres.IsWriteProtected.Should().BeFalse();
	}

	/// <summary>
	///     Every slide keeps its own pictures, however often the presentation is saved while slides are added. Syncfusion
	///     loses the picture fills of slides it already saved when the same object is saved again.
	/// </summary>
	[Fact]
	public async Task Save_RepeatedWhileAddingSlides_KeepsThePicturesOfEverySlide()
	{
		var ct = TestContext.Current.CancellationToken;
		var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.pptx");
		File.Copy(TemplatePath, path);
		try
		{
			using var template = await _opener.OpenPresentationReadOnlyAsync(new PresentationIdentifier(TemplatePath), ct);
			using (var output = await _opener.OpenPresentationAsync(new PresentationIdentifier(path), ct))
			{
				while (output.SlideCount > 0) output.RemoveSlideAt(0);
				for (var i = 0; i < 4; i++)
				{
					output.AddSlide(template.Slides.First().Clone());
					if (i % 2 == 1) output.Save(path);
				}
			}

			using var saved = await _opener.OpenPresentationReadOnlyAsync(new PresentationIdentifier(path), ct);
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
