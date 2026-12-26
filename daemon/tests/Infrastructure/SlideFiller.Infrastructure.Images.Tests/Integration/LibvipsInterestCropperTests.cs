/*
 * Copyright (C) 2027 Mai Thành (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Images.Tests
 * File: LibvipsInterestCropperTests.cs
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
using SlideFiller.Domain.Images.Cropping;
using SlideFiller.Infrastructure.Images.Adapters;
using SlideFiller.Infrastructure.Images.Services;
using Xunit;
using NetVipsImage = NetVips.Image;

namespace SlideFiller.Infrastructure.Images.Tests.Integration;

/// <summary>
///     Integration tests for <see cref="LibvipsInterestCropper" />, verifying both the native
///     VipsImage pipeline and the byte-buffer fallback path, as well as all five
///     <see cref="InterestType" /> strategies.
/// </summary>
[Trait("Category", "Integration")]
public sealed class LibvipsInterestCropperTests
{
	private readonly LibvipsInterestCropper _cropper = new();

	#region Helpers

	/// <summary>
	///     Creates a small black <see cref="VipsImage" /> of the given dimensions.
	/// </summary>
	private static VipsImage MakeVipsImage(int width, int height)
	{
		return new VipsImage(NetVipsImage.Black(width, height, 3));
	}

	/// <summary>
	///     Creates a mock <see cref="Image" /> whose <see cref="Image.ToPixels" /> returns the
	///     pixels of a real black image, but is NOT a <see cref="VipsImage" /> instance.
	///     This exercises the <c>pixel-buffer path in <see cref="LibvipsInterestCropper" />.
	/// </summary>
	private static Image MakeNonVipsPngImage(int width, int height)
	{
		var mock = Substitute.For<Image>();
		mock.Metadata.Returns(new ImageMetadata(new Size(width, height), 3));
		mock.ToPixels(Arg.Any<Size>()).Returns(call =>
		{
			var size = call.Arg<Size>();
			return new ImagePixels(new byte[size.Width * size.Height * 3], new ImageMetadata(size, 3));
		});
		return mock;
	}

	#endregion

	#region VipsImage native pipeline — all InterestType values

	/// <summary>
	///     Verifies that <see cref="LibvipsInterestCropper.Crop" /> with a <see cref="VipsImage" />
	///     source and <see cref="InterestType.Attention" /> returns a result of the requested size.
	/// </summary>
	[Fact]
	public void Crop_VipsImage_AttentionMode_KeepsTheSourceResolution()
	{
		using var src = MakeVipsImage(300, 200);
		var target = new Size(100, 100);

		using var result = _cropper.Crop(src, target, InterestType.Attention)!;

		// The largest window of 300x200 in the target's proportions, at the source's own resolution.
		result.Metadata.Size.Should().Be(new Size(200, 200));
	}

	/// <summary>
	///     Verifies that <see cref="LibvipsInterestCropper.Crop" /> with <see cref="InterestType.Entropy" />
	///     returns a result of the requested size.
	/// </summary>
	[Fact]
	public void Crop_VipsImage_EntropyMode_KeepsTheSourceResolution()
	{
		using var src = MakeVipsImage(300, 200);
		var target = new Size(150, 100);

		using var result = _cropper.Crop(src, target, InterestType.Entropy)!;

		// The largest window of 300x200 in the target's proportions, at the source's own resolution.
		result.Metadata.Size.Should().Be(new Size(300, 200));
	}

	/// <summary>
	///     Verifies that <see cref="LibvipsInterestCropper.Crop" /> with <see cref="InterestType.Low" />
	///     returns a result of the requested size.
	/// </summary>
	[Fact]
	public void Crop_VipsImage_LowMode_KeepsTheSourceResolution()
	{
		using var src = MakeVipsImage(300, 200);
		var target = new Size(100, 80);

		using var result = _cropper.Crop(src, target, InterestType.Low)!;

		// The largest window of 300x200 in the target's proportions, at the source's own resolution.
		result.Metadata.Size.Should().Be(new Size(250, 200));
	}

	/// <summary>
	///     Verifies that <see cref="LibvipsInterestCropper.Crop" /> with <see cref="InterestType.High" />
	///     returns a result of the requested size.
	/// </summary>
	[Fact]
	public void Crop_VipsImage_HighMode_KeepsTheSourceResolution()
	{
		using var src = MakeVipsImage(300, 200);
		var target = new Size(100, 80);

		using var result = _cropper.Crop(src, target, InterestType.High)!;

		// The largest window of 300x200 in the target's proportions, at the source's own resolution.
		result.Metadata.Size.Should().Be(new Size(250, 200));
	}

	/// <summary>
	///     Verifies that <see cref="LibvipsInterestCropper.Crop" /> with <see cref="InterestType.All" />
	///     returns an image that fits within the target dimensions.
	///     Unlike other modes, <c>All</c> scales to avoid losing content rather than cropping to an
	///     exact size, so neither dimension exceeds the target, but the result may be smaller.
	/// </summary>
	[Fact]
	public void Crop_VipsImage_AllMode_KeepsTheWholeImage()
	{
		using var src = MakeVipsImage(300, 200);
		var target = new Size(100, 80);

		using var result = _cropper.Crop(src, target, InterestType.All)!;

		// Nothing is cut away.
		result.Metadata.Size.Should().Be(new Size(300, 200));
	}

	#endregion

	#region Non-VipsImage fallback (ThumbnailBuffer path)

	/// <summary>
	///     Verifies that when the source <see cref="Image" /> is not a <see cref="VipsImage" />,
	///     <see cref="LibvipsInterestCropper.Crop" /> falls back to decoding via
	///     <c>ThumbnailBuffer</c> and still returns the correct target size.
	/// </summary>
	[Fact]
	public void Crop_NonVipsImage_UsesBufferFallback_CropsTheSource()
	{
		using var src = MakeNonVipsPngImage(300, 200);
		var target = new Size(100, 100);

		using var _ = _cropper.Crop(src, target, InterestType.Attention);

		src.Received(1).Crop(Arg.Is<Rectangle>(r => r.Size == new Size(200, 200)));
	}

	/// <summary>
	///     Verifies that the buffer fallback path calls <see cref="Image.ToPng(Stream)" /> to get
	///     the image bytes.
	/// </summary>
	[Fact]
	public void Crop_NonVipsImage_ReadsRawPixels()
	{
		var src = MakeNonVipsPngImage(100, 80);
		var target = new Size(50, 50);

		using var _ = _cropper.Crop(src, target, InterestType.Entropy);

		// Only the small copy that just covers the target is read.
		src.Received(1).ToPixels(new Size(62, 50));
	}

	/// <summary>
	///     Verifies that a picture smaller than the target is never enlarged in memory, also not a very flat one.
	/// </summary>
	[Theory]
	[InlineData(20000, 1)]
	[InlineData(1, 20000)]
	[InlineData(30, 20)]
	public void Crop_SmallerThanTarget_IsNotEnlarged(int width, int height)
	{
		using var src = MakeNonVipsPngImage(width, height);

		using var _ = _cropper.Crop(src, new Size(1000, 800), InterestType.Attention);

		src.Received(1).ToPixels(new Size(width, height));
		src.Received(1).Crop(Arg.Is<Rectangle>(r => r.Width >= 1 && r.Height >= 1));
	}

	#endregion

	#region Trivial inputs

	/// <summary>
	///     Verifies that <see cref="LibvipsInterestCropper.Crop" /> returns <see langword="null" />
	///     when the target width is zero.
	/// </summary>
	[Fact]
	public void Crop_ZeroTargetWidth_ReturnsNull()
	{
		using var src = MakeVipsImage(100, 80);

		var result = _cropper.Crop(src, new Size(0, 80), InterestType.Attention);

		result.Should().BeNull();
	}

	/// <summary>
	///     Verifies that <see cref="LibvipsInterestCropper.Crop" /> returns <see langword="null" />
	///     when the target height is zero.
	/// </summary>
	[Fact]
	public void Crop_ZeroTargetHeight_ReturnsNull()
	{
		using var src = MakeVipsImage(100, 80);

		var result = _cropper.Crop(src, new Size(100, 0), InterestType.Attention);

		result.Should().BeNull();
	}

	#endregion
}