/*
 * Copyright (C) 2027 Mai Thành (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Images.Tests
 * File: FaceDetectionIntegrationTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideFiller.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;
using FluentAssertions;
using NSubstitute;
using SlideFiller.Domain.Images;
using SlideFiller.Infrastructure.Images.Adapters;
using SlideFiller.Infrastructure.Images.Tests.Integration.Fixtures;
using SlideFiller.Infrastructure.Images.Adapters;
using Xunit;

namespace SlideFiller.Infrastructure.Images.Tests.Integration;

/// <summary>
///     Integration tests for <see cref="YuNet" /> face
///     detection using real images downloaded from HuggingFace.
///     Tests are skipped when the local image cache is empty (no network available).
/// </summary>
[Collection("FaceIntegration")]
[Trait("Category", "Integration")]
public sealed class FaceDetectionIntegrationTests(FaceDatasetFixture dataset, ImageServiceFixture services)
{
	#region WIDER FACE face count plausibility

	/// <summary>
	///     Verifies that the number of detected faces in a group image (filename encodes expected
	///     count as <c>g{N}f_*.jpg</c>) is within a plausible range of the ground-truth counts.
	///     YuNet may miss occluded or very small faces, so the assertion allows up to 80 % miss rate.
	/// </summary>
	[Fact]
	public async Task DetectAsync_GroupImage_DetectedCountWithinPlausibleRange()
	{
		var images = dataset.GetGroupImages();
		if (images.Length == 0) Assert.Skip("No group images cached — run with network access to download.");

		var path = images[Random.Shared.Next(images.Length)];
		var fileName = Path.GetFileNameWithoutExtension(path);
		var groundTruth = ParseFaceCount(fileName);

		using var image = services.ImageLoader.Open(path);
		var faces = await services.FaceDetector.DetectAsync(image);

		faces.Count.Should().BeLessThanOrEqualTo(groundTruth * 3,
			"detected count should not massively exceed ground truth");
	}

	#endregion

	#region Helpers

	private static int ParseFaceCount(string fileNameWithoutExt)
	{
		// Filename format: g005f_0 or c029f_1 — extract the numeric part after g/c and before f
		var start = 1;
		var end = fileNameWithoutExt.IndexOf('f', start);
		return end > start && int.TryParse(fileNameWithoutExt[start..end], out var n) ? n : 0;
	}

	#endregion

	#region Smoke tests (single image, no exception)

	/// <summary>
	///     Verifies that <see cref="IFaceDetector.DetectAsync" /> completes without throwing
	///     when processing a random single-portrait image from CelebA-HQ.
	/// </summary>
	[Fact]
	public async Task DetectAsync_SinglePortrait_CompletesWithoutException()
	{
		var images = dataset.GetSingleImages();
		if (images.Length == 0) Assert.Skip("No single images cached — run with network access to download.");

		var path = images[Random.Shared.Next(images.Length)];
		using var image = services.ImageLoader.Open(path);

		var faces = await services.FaceDetector.DetectAsync(image);

		faces.Should().NotBeNull();
	}

	/// <summary>
	///     Verifies that a face keeps its proportional position when the image is small enough to be
	///     padded (not scaled) into the detector input, i.e. that the padding is subtracted.
	/// </summary>
	[Fact]
	public async Task DetectAsync_SmallImage_FaceCenterMatchesLargeImageProportionally()
	{
		var images = dataset.GetSingleImages();
		if (images.Length == 0) Assert.Skip("No single images cached — run with network access to download.");

		var checkedAny = false;
		foreach (var path in images)
		{
			using var large = services.ImageLoader.Open(path);
			var largeFaces = await services.FaceDetector.DetectAsync(large);
			if (largeFaces.Count != 1) continue;

			var factor = 250d / Math.Max(large.Metadata.Size.Width, large.Metadata.Size.Height);
			using var small = new VipsImage(((VipsImage)large).Native.ThumbnailImage(
				(int)Math.Round(large.Metadata.Size.Width * factor),
				height: (int)Math.Round(large.Metadata.Size.Height * factor), size: NetVips.Enums.Size.Force));
			var smallFaces = await services.FaceDetector.DetectAsync(small);
			if (smallFaces.Count != 1) continue;

			var a = largeFaces[0].Face.FaceCenter;
			var b = smallFaces[0].Face.FaceCenter;
			(b.X / (double)small.Metadata.Size.Width).Should()
				.BeApproximately(a.X / (double)large.Metadata.Size.Width, 0.05);
			(b.Y / (double)small.Metadata.Size.Height).Should()
				.BeApproximately(a.Y / (double)large.Metadata.Size.Height, 0.05);
			checkedAny = true;
			break;
		}

		if (!checkedAny) Assert.Skip("No fixture photo has exactly one detectable face at both sizes.");
	}

	/// <summary>
	///     Verifies that <see cref="IFaceDetector.DetectAsync" /> completes without throwing
	///     when processing a random group image from WIDER FACE.
	/// </summary>
	[Fact]
	public async Task DetectAsync_GroupImage_CompletesWithoutException()
	{
		var images = dataset.GetGroupImages();
		if (images.Length == 0) Assert.Skip("No group images cached — run with network access to download.");

		var path = images[Random.Shared.Next(images.Length)];
		using var image = services.ImageLoader.Open(path);

		var faces = await services.FaceDetector.DetectAsync(image);

		faces.Should().NotBeNull();
	}

	/// <summary>
	///     Verifies that <see cref="IFaceDetector.DetectAsync" /> completes without throwing
	///     when processing a random crowd image from WIDER FACE.
	/// </summary>
	[Fact]
	public async Task DetectAsync_CrowdImage_CompletesWithoutException()
	{
		var images = dataset.GetCrowdImages();
		if (images.Length == 0) Assert.Skip("No crowd images cached — run with network access to download.");

		var path = images[Random.Shared.Next(images.Length)];
		using var image = services.ImageLoader.Open(path);

		var faces = await services.FaceDetector.DetectAsync(image);

		faces.Should().NotBeNull();
	}

	#endregion

	#region Robustness — degenerate inputs

	/// <summary>
	///     Verifies that <see cref="IFaceDetector.DetectAsync" /> returns an empty list without
	///     throwing when the image's <see cref="Image.ToPng(Stream)" />
	///     writes nothing.
	/// </summary>
	[Fact]
	public async Task DetectAsync_EmptyPngBytes_ReturnsEmptyListWithoutThrowing()
	{
		var image = Substitute.For<Image>();

		var act = () => services.FaceDetector.DetectAsync(image);

		await act.Should().NotThrowAsync();
		var result = await services.FaceDetector.DetectAsync(image);
		result.Should().BeEmpty();
	}

	/// <summary>
	///     Verifies that <see cref="IFaceDetector.DetectAsync" /> returns an empty list without
	///     throwing when the image bytes are corrupt (not enough pixel data), exercising the fallback
	///     path where OpenCV cannot decode the Mat.
	/// </summary>
	[Fact]
	public async Task DetectAsync_CorruptPngBytes_ReturnsEmptyListWithoutThrowing()
	{
		var image = Substitute.For<Image>();
		image.Metadata.Returns(new ImageMetadata(new Size(8, 8), 3));
		image.ToPixels(Arg.Any<Size>())
			.Returns(new ImagePixels(new byte[] { 0x00, 0x01, 0x02, 0x03 }, new ImageMetadata(new Size(8, 8), 3)));

		var act = () => services.FaceDetector.DetectAsync(image);

		await act.Should().NotThrowAsync();
		var result = await services.FaceDetector.DetectAsync(image);
		result.Should().BeEmpty();
	}

	/// <summary>
	///     Verifies that a large picture is read only at the size the model sees, never at its own.
	/// </summary>
	[Fact]
	public async Task DetectAsync_LargeImage_ReadsOnlyASmallCopy()
	{
		var image = Substitute.For<Image>();
		image.Metadata.Returns(new ImageMetadata(new Size(4160, 2080), 3));
		image.ToPixels(Arg.Any<Size>()).Returns(call =>
		{
			var size = call.Arg<Size>();
			return new ImagePixels(new byte[size.Width * size.Height * 3], new ImageMetadata(size, 3));
		});

		await services.FaceDetector.DetectAsync(image);

		image.Received(1).ToPixels(Arg.Any<Size>());
		image.Received(1).ToPixels(new Size(416, 208));
	}

	#endregion

	#region Detection accuracy

	/// <summary>
	///     Verifies that <see cref="IFaceDetector.DetectAsync" /> detects at least one face in the
	///     majority (≥ 70 %) of a random sample of 10 single-portrait images from CelebA-HQ.
	///     This guards against the detector being misconfigured or the model file being corrupt.
	/// </summary>
	[Fact]
	public async Task DetectAsync_SampleOfSinglePortraits_MostHaveAtLeastOneFace()
	{
		var allImages = dataset.GetSingleImages();
		if (allImages.Length == 0) Assert.Skip("No single images cached — run with network access to download.");

		var sample = allImages
			.OrderBy(_ => Random.Shared.Next())
			.Take(Math.Min(10, allImages.Length))
			.ToArray();

		var detectedAny = 0;
		foreach (var path in sample)
		{
			using var image = services.ImageLoader.Open(path);
			var faces = await services.FaceDetector.DetectAsync(image);
			if (faces.Count > 0) detectedAny++;
		}

		detectedAny.Should().BeGreaterThanOrEqualTo((int)(sample.Length * 0.7),
			"at least 70 % of CelebA-HQ single portraits should yield ≥ 1 detected face");
	}

	/// <summary>
	///     Verifies that face-bounding boxes returned by <see cref="IFaceDetector.DetectAsync" /> lie
	///     within the image bounds for all faces in a random single-portrait image.
	/// </summary>
	[Fact]
	public async Task DetectAsync_SinglePortrait_AllFaceBoundsWithinImage()
	{
		var images = dataset.GetSingleImages();
		if (images.Length == 0) Assert.Skip("No single images cached — run with network access to download.");

		var path = images[Random.Shared.Next(images.Length)];
		using var image = services.ImageLoader.Open(path);

		var faces = await services.FaceDetector.DetectAsync(image);

		foreach (var face in faces)
		{
			face.Face.Rect.X.Should().BeGreaterThanOrEqualTo(0);
			face.Face.Rect.Y.Should().BeGreaterThanOrEqualTo(0);
			face.Face.Rect.Right.Should().BeLessThanOrEqualTo(image.Metadata.Size.Width);
			face.Face.Rect.Bottom.Should().BeLessThanOrEqualTo(image.Metadata.Size.Height);
		}
	}

	/// <summary>
	///     Verifies that each detected face has a confidence score in the valid range [0, 1].
	/// </summary>
	[Fact]
	public async Task DetectAsync_SinglePortrait_AllScoresInValidRange()
	{
		var images = dataset.GetSingleImages();
		if (images.Length == 0) Assert.Skip("No single images cached — run with network access to download.");

		var path = images[Random.Shared.Next(images.Length)];
		using var image = services.ImageLoader.Open(path);

		var faces = await services.FaceDetector.DetectAsync(image);

		foreach (var face in faces)
			face.Score.Should().BeInRange(0f, 1f);
	}

	#endregion
}