/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents.Tests
 * File: SlideRendererTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SlideFiller.Application.Settings.Ports;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Settings;
using SlideFiller.Infrastructure.Documents.Services;
using Xunit;

namespace SlideFiller.Infrastructure.Documents.Tests.Integration;

/// <summary>Tests of the slide previews, rendered from a copy of a real presentation.</summary>
[Trait("Category", "Integration")]
public sealed class SlideRendererTests : IDisposable
{
	private readonly PresentationIdentifier _presentation =
		new(Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.pptx"));

	private readonly SfSlideRenderer _renderer;
	private readonly ISettingProvider _settings = Substitute.For<ISettingProvider>();

	/// <summary>Registers the Syncfusion license and copies the template.</summary>
	public SlideRendererTests()
	{
		// Not through SyncfusionLicense itself: a Release build renames it.
		new ServiceCollection().AddDocumentServices();
		File.Copy(Path.Combine("fixtures", "data", "Template.pptx"), _presentation.Path);
		_settings.Current.Returns(new Setting());
		_renderer = new SfSlideRenderer(_settings, NullLogger<SfSlideRenderer>.Instance);
	}

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	/// <inheritdoc />
	public void Dispose()
	{
		File.Delete(_presentation.Path);
	}

	/// <summary>Every requested slide gets its own PNG file, in the requested order.</summary>
	[Fact]
	public async Task RenderAsync_SeveralSlides_ReturnsOnePictureEachInOrder()
	{
		var previews = (await _renderer.RenderAsync(_presentation, [new SlideIdentifier(2), new SlideIdentifier(1)], Ct)).Require();

		previews.Select(preview => preview.Slide).Should().Equal(2, 1);
		previews.Should().OnlyContain(preview => preview.Error == null);
		previews.Select(preview => preview.Path).Should().OnlyHaveUniqueItems();
		foreach (var preview in previews)
			(await File.ReadAllBytesAsync(preview.Path!, TestContext.Current.CancellationToken)).Take(4).Should().Equal(0x89, 0x50, 0x4E, 0x47);
	}

	/// <summary>A slide past the end says why, and the others are still rendered.</summary>
	[Fact]
	public async Task RenderAsync_SlideOutOfRange_SaysWhyAndRendersTheOthers()
	{
		var previews = (await _renderer.RenderAsync(_presentation, [new SlideIdentifier(9), new SlideIdentifier(1)], Ct)).Require();

		previews[0].Should()
			.BeEquivalentTo(new { Path = (string?)null, Error = new TemplateProblem.InvalidSlide(_presentation.Path, 9) });
		previews[1].Path.Should().NotBeNull();
	}

	/// <summary>A stored picture is returned without opening the presentation again.</summary>
	[Fact]
	public async Task RenderAsync_StoredPreview_DoesNotOpenThePresentation()
	{
		var first = (await _renderer.RenderAsync(_presentation, [new SlideIdentifier(1)], Ct)).Require();

		await using var locked = new FileStream(_presentation.Path, FileMode.Open, FileAccess.Read, FileShare.None);
		var second = (await _renderer.RenderAsync(_presentation, [new SlideIdentifier(1)], Ct)).Require();

		second.Should().Equal(first);
	}

	/// <summary>Another fallback font gives a new picture, because the stored one was drawn with the old font.</summary>
	[Fact]
	public async Task RenderAsync_AnotherFallbackFont_RendersAgain()
	{
		var first = (await _renderer.RenderAsync(_presentation, [new SlideIdentifier(1)], Ct)).Require();
		_settings.Current.Returns(new Setting
			{ Preview = new Setting.PreviewSetting { FallbackFont = "DejaVu Sans" } });

		var second = (await _renderer.RenderAsync(_presentation, [new SlideIdentifier(1)], Ct)).Require();

		second.Single().Path.Should().NotBe(first.Single().Path);
	}

	/// <summary>A missing presentation fails the whole request.</summary>
	[Fact]
	public async Task RenderAsync_MissingPresentation_Throws()
	{
		var previews = await _renderer.RenderAsync(new PresentationIdentifier("missing.pptx"),
			[new SlideIdentifier(1)], Ct);

		previews.Problem.Should().Be(new TemplateProblem.NotFound("missing.pptx"));
	}
}