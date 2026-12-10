/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Images.Tests
 * File: YuNetPixelPathTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using NSubstitute;
using OpenCvSharp;
using SlideGenerator.Application.Images.Loading;
using SlideGenerator.Infrastructure.Images.Faces;
using SlideGenerator.Infrastructure.Images.Loading;
using SlideGenerator.Infrastructure.Images.Tests.Integration.Fixtures;
using Xunit;
using NetVipsImage = NetVips.Image;

namespace SlideGenerator.Infrastructure.Images.Tests.Integration;

/// <summary>
///     Verifies that the raw-pixel fast path of <see cref="YuNet" /> gives the same result as the
///     PNG round trip used for non-libvips images.
/// </summary>
[Collection("FaceIntegration")]
[Trait("Category", "Integration")]
public sealed class YuNetPixelPathTests(FaceDatasetFixture dataset, ImageServiceFixture services)
{
	/// <summary>
	///     Verifies that <see cref="YuNet.FromVips" /> builds exactly the BGR matrix that decoding the PNG
	///     of the same image gives, for grey, grey+alpha, RGB and RGBA inputs.
	/// </summary>
	[Theory]
	[InlineData(1)]
	[InlineData(2)]
	[InlineData(3)]
	[InlineData(4)]
	public void FromVips_Bands_MatchesPngDecode(int bands)
	{
		using var noise = NetVipsImage.Gaussnoise(37, 23, mean: 128, sigma: 60);
		var parts = Enumerable.Range(0, bands)
			.Select(i => noise.Linear([1.0], [i * 20.0]).Cast(NetVips.Enums.BandFormat.Uchar)).ToArray();
		using var channels = bands == 1 ? parts[0] : parts[0].Bandjoin(parts[1..]);
		using var tagged = channels.Copy(interpretation: bands <= 2
			? NetVips.Enums.Interpretation.Bw
			: NetVips.Enums.Interpretation.Srgb);
		using var png = new MemoryStream();
		new VipsImage(tagged).ToPng(png);
		using var expected = Mat.FromImageData(png.ToArray());

		using var actual = YuNet.FromVips(tagged);

		actual.Should().NotBeNull();
		actual!.Size().Should().Be(expected.Size());
		actual.Type().Should().Be(expected.Type());
		using var diff = new Mat();
		Cv2.Absdiff(actual, expected, diff);
		Cv2.CountNonZero(diff.Reshape(1)).Should().Be(0);
	}

	/// <summary>
	///     Verifies that <see cref="YuNet.FromVips" /> declines (returns <see langword="null" />) a 16-bit
	///     image so the PNG fallback keeps handling it.
	/// </summary>
	[Fact]
	public void FromVips_SixteenBit_ReturnsNull()
	{
		using var img = NetVipsImage.Black(8, 8, 3).Cast(NetVips.Enums.BandFormat.Ushort)
			.Copy(interpretation: NetVips.Enums.Interpretation.Rgb16);

		YuNet.FromVips(img).Should().BeNull();
	}

	/// <summary>
	///     Verifies that detecting faces on fixture photos gives identical results through the raw-pixel
	///     path (a real <see cref="VipsImage" />) and the PNG path (a wrapper that is not a
	///     <see cref="VipsImage" />).
	/// </summary>
	[Fact]
	public async Task DetectAsync_FixtureImages_SameFacesOnBothPaths()
	{
		var paths = dataset.GetSingleImages().Take(5).Concat(dataset.GetGroupImages().Take(3)).ToArray();
		if (paths.Length == 0) Assert.Skip("No face fixtures cached.");

		foreach (var path in paths)
		{
			using var vips = services.ImageLoader.Open(path);
			var viaPng = Substitute.For<IImage>();
			viaPng.When(i => i.ToPng(Arg.Any<Stream>())).Do(c => vips.ToPng(c.Arg<Stream>()));

			var fast = await services.FaceDetector.DetectAsync(vips);
			var slow = await services.FaceDetector.DetectAsync(viaPng);

			fast.Should().BeEquivalentTo(slow, path);
		}
	}
}
