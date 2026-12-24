/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Images.Tests
 * File: AnchorCropperIntegrationTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;
using System.Numerics;
using FluentAssertions;
using SlideFiller.Domain.Images.Cropping;
using SlideFiller.Infrastructure.Images.Adapters;
using SlideFiller.Infrastructure.Images.Tests.Integration.Fixtures;
using Xunit;

namespace SlideFiller.Infrastructure.Images.Tests.Integration;

/// <summary>
///     Integration tests for <see cref="SlideFiller.Application.Images.Cropping.AnchorCropper" />
///     using real images and a real <see cref="YuNet" />
///     face detector. Tests are skipped when the local image cache is empty.
/// </summary>
[Collection("FaceIntegration")]
[Trait("Category", "Integration")]
public sealed class AnchorCropperIntegrationTests(FaceDatasetFixture dataset, ImageServiceFixture services)
{
	#region AnchorType.Eyes

	/// <summary>
	///     Verifies that <see cref="AnchorType.Eyes" /> with a rule-of-thirds pivot returns a
	///     non-null image when eye landmarks are detected.
	/// </summary>
	[Fact]
	public async Task CropAsync_EyesAnchorRuleOfThirds_PortraitWithEyes_ReturnsNonNull()
	{
		var images = dataset.GetSingleImages();
		if (images.Length == 0) Assert.Skip("No single images cached.");

		var path = images[Random.Shared.Next(images.Length)];
		using var image = services.ImageLoader.Open(path);

		var faces = await services.FaceDetector.DetectAsync(image);
		var hasEyes = faces.Any(f => f.Face is { RightEye: not null, LeftEye: not null });
		if (!hasEyes) Assert.Skip("No eye landmarks detected in this image — skip.");

		using var cropped = await services.AnchorCropper.CropAsync(image, new Size(512, 384),
			new AnchorOption { Type = AnchorType.Eyes, Pivot = new Vector2(0.5f, 1 / 3f) });

		cropped.Should().NotBeNull();
		cropped.Metadata.Size.Width.Should().BeLessThanOrEqualTo(512);
		cropped.Metadata.Size.Height.Should().BeLessThanOrEqualTo(384);
	}

	#endregion

	#region Left and right

	/// <summary>Right and left are the person's own: in an upright portrait the right eye is left of the left eye.</summary>
	[Fact]
	public async Task DetectAsync_Portrait_RightEyeIsLeftOfLeftEye()
	{
		var path = dataset.GetSingleImages().Order(StringComparer.Ordinal).FirstOrDefault();
		if (path is null) Assert.Skip("No single images cached.");
		using var image = services.ImageLoader.Open(path);

		var faces = await services.FaceDetector.DetectAsync(image);
		var face = faces.Select(f => f.Face).FirstOrDefault(f => f is { RightEye: not null, LeftEye: not null });
		if (face.RightEye is null) Assert.Skip("No eye landmarks detected in this image.");

		face.RightEye!.Value.X.Should().BeLessThan(face.LeftEye!.Value.X);
	}

	#endregion

	#region AnchorType.Image — always succeeds

	/// <summary>
	///     Verifies that <see cref="AnchorType.Image" /> returns a non-null image whose dimensions
	///     fit within the requested target size (aspect-ratio preserving resize may produce smaller
	///     dimensions on one axis).
	/// </summary>
	[Fact]
	public async Task CropAsync_ImageAnchor_ReturnsImageWithinTargetBounds()
	{
		var images = dataset.GetSingleImages();
		if (images.Length == 0) Assert.Skip("No single images cached.");

		var path = images[Random.Shared.Next(images.Length)];
		using var image = services.ImageLoader.Open(path);
		var target = new Size(300, 300);

		using var cropped = await services.AnchorCropper.CropAsync(image, target,
			new AnchorOption { Type = AnchorType.Image });

		cropped.Should().NotBeNull();
		cropped.Metadata.Size.Width.Should().BeLessThanOrEqualTo(target.Width);
		cropped.Metadata.Size.Height.Should().BeLessThanOrEqualTo(target.Height);
	}

	/// <summary>
	///     Verifies that <see cref="AnchorType.Image" /> with a non-zero ratio offsets the anchor
	///     point and still returns a valid image.
	/// </summary>
	[Fact]
	public async Task CropAsync_ImageAnchorWithRatio_ReturnsNonNull()
	{
		var images = dataset.GetSingleImages();
		if (images.Length == 0) Assert.Skip("No single images cached.");

		var path = images[Random.Shared.Next(images.Length)];
		using var image = services.ImageLoader.Open(path);

		using var cropped = await services.AnchorCropper.CropAsync(image, new Size(200, 300),
			new AnchorOption { Type = AnchorType.Image, Ratio = new Vector2(0.1f, -0.1f) });

		cropped.Should().NotBeNull();
	}

	#endregion

	#region AnchorType.Face

	/// <summary>
	///     Verifies that <see cref="AnchorType.Face" /> returns a non-null image when at least one
	///     face is detected in the portrait. The test is skipped (not failed) when YuNet detects
	///     no face, as detection is probabilistic on the cached dataset.
	/// </summary>
	[Fact]
	public async Task CropAsync_FaceAnchor_PortraitWithFace_ReturnsNonNull()
	{
		var images = dataset.GetSingleImages();
		if (images.Length == 0) Assert.Skip("No single images cached.");

		var path = images[Random.Shared.Next(images.Length)];
		using var image = services.ImageLoader.Open(path);

		var faces = await services.FaceDetector.DetectAsync(image);
		if (faces.Count == 0) Assert.Skip("YuNet detected no face in this image — skip rather than fail.");

		using var cropped = await services.AnchorCropper.CropAsync(image, new Size(400, 400),
			new AnchorOption { Type = AnchorType.Face });

		cropped.Should().NotBeNull();
		cropped.Metadata.Size.Width.Should().BeLessThanOrEqualTo(400);
		cropped.Metadata.Size.Height.Should().BeLessThanOrEqualTo(400);
	}

	/// <summary>
	///     Verifies that <see cref="AnchorType.Face" /> returns <see langword="null" /> when
	///     no face is detected.
	/// </summary>
	[Fact]
	public async Task CropAsync_FaceAnchor_GroupImageWithNoDetection_ReturnsNull()
	{
		var images = dataset.GetGroupImages();
		if (images.Length == 0) Assert.Skip("No group images cached.");

		// Pick an image where YuNet detects 0 faces (very small/occluded faces in crowd)
		string? zeroFacePath = null;
		foreach (var path in images.OrderBy(_ => Random.Shared.Next()).Take(10))
		{
			using var img = services.ImageLoader.Open(path);
			var faces = await services.FaceDetector.DetectAsync(img);
			if (faces.Count != 0) continue;
			zeroFacePath = path;
			break;
		}

		if (zeroFacePath is null) Assert.Skip("All sampled images had detectable faces — skip.");

		using var image = services.ImageLoader.Open(zeroFacePath);
		var result = await services.AnchorCropper.CropAsync(image, new Size(200, 200),
			new AnchorOption { Type = AnchorType.Face });

		result.Should().BeNull("AnchorCropper must return null when no face is detected");
	}

	#endregion
}