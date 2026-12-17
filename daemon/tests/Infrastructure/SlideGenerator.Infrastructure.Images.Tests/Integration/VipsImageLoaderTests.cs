/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Images.Tests
 * File: VipsImageLoaderTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;
using FluentAssertions;
using NetVips;
using SlideGenerator.Domain.Images;
using SlideGenerator.Infrastructure.Images.Services;
using Xunit;
using NetVipsImage = NetVips.Image;

namespace SlideGenerator.Infrastructure.Images.Tests.Integration;

/// <summary>
///     Integration tests for <see cref="VipsImageLoader" />, verifying image loading, metadata
///     retrieval, and the graceful error handling of <see cref="VipsImageLoader.TryGetMetadata" />.
///     Images used by these tests are written to and deleted from the temp directory.
/// </summary>
[Trait("Category", "Integration")]
public sealed class VipsImageLoaderTests : IDisposable
{
	private readonly VipsImageLoader _loader = new();
	private readonly List<string> _tempFiles = [];

	/// <inheritdoc />
	public void Dispose()
	{
		foreach (var f in _tempFiles.Where(File.Exists))
			File.Delete(f);
	}

	#region Helpers

	/// <summary>
	///     Creates a temporary PNG file of the given dimensions and registers it for cleanup.
	/// </summary>
	private string CreateTempPng(int width, int height)
	{
		using var native = NetVipsImage.Black(width, height, 3);
		var path = Path.ChangeExtension(Path.GetTempFileName(), ".png");
		native.WriteToFile(path);
		_tempFiles.Add(path);
		return path;
	}

	/// <summary>
	///     Writes arbitrary bytes to a temp file and registers it for cleanup.
	/// </summary>
	private string CreateCorruptFile()
	{
		var path = Path.ChangeExtension(Path.GetTempFileName(), ".png");
		File.WriteAllBytes(path, [0x00, 0x01, 0x02, 0x03]);
		_tempFiles.Add(path);
		return path;
	}

	#endregion

	#region Open

	/// <summary>
	///     Verifies that <see cref="VipsImageLoader.Open" /> loads a valid file and returns an
	///     image with the correct dimensions.
	/// </summary>
	[Fact]
	public void Open_ExistingPngFile_ReturnsImageWithCorrectDimensions()
	{
		var path = CreateTempPng(100, 80);

		using var image = _loader.Open(path);

		image.Metadata.Size.Width.Should().Be(100);
		image.Metadata.Size.Height.Should().Be(80);
	}

	/// <summary>
	///     Verifies that <see cref="VipsImageLoader.Open" /> throws a <see cref="VipsException" />
	///     when the file does not exist.
	/// </summary>
	[Fact]
	public void Open_NonExistentFile_ThrowsVipsException()
	{
		var act = () => _loader.Open(Path.Combine(Path.GetTempPath(), "does_not_exist_xyz.png"));

		act.Should().Throw<VipsException>();
	}

	#endregion

	#region EXIF orientation

	/// <summary>
	///     Creates a temporary 40x20 JPEG, left half red and right half blue, tagged with EXIF orientation 6.
	/// </summary>
	private string CreateRotatedJpeg()
	{
		using var red = NetVipsImage.Black(20, 20, 3).Linear([1.0], [255.0, 0, 0]).Cast(Enums.BandFormat.Uchar);
		using var blue = NetVipsImage.Black(20, 20, 3).Linear([1.0], [0, 0, 255.0]).Cast(Enums.BandFormat.Uchar);
		using var joined = red.Join(blue, Enums.Direction.Horizontal);
		var tagged = joined.Mutate(m => m.Set(GValue.GIntType, "orientation", 6));
		var path = Path.ChangeExtension(Path.GetTempFileName(), ".jpg");
		tagged.WriteToFile(path, new VOption { { "Q", 100 } });
		_tempFiles.Add(path);
		return path;
	}

	/// <summary>
	///     Verifies that an image with EXIF orientation 6 is opened upright: dimensions swapped and
	///     pixels rotated (the left half ends up at the top), from a path and from a stream.
	/// </summary>
	[Fact]
	public void Open_ExifOrientation6_ReturnsRotatedImage()
	{
		var path = CreateRotatedJpeg();

		using var fromPath = _loader.Open(path);
		using var stream = File.OpenRead(path);
		using var fromStream = _loader.Open(stream);

		foreach (var image in new[] { fromPath, fromStream })
		{
			image.Metadata.Size.Should().Be(new Size(20, 40));
			var pixels = image.ToPixels();
			var data = pixels.Data.Span;
			var top = (5 * 20 + 10) * 3;
			var bottom = (35 * 20 + 10) * 3;
			data[top].Should().BeGreaterThan(200);
			data[top + 2].Should().BeLessThan(50);
			data[bottom].Should().BeLessThan(50);
			data[bottom + 2].Should().BeGreaterThan(200);
		}
	}

	#endregion

	#region GetInfo

	/// <summary>
	///     Verifies that <see cref="VipsImageLoader.GetMetadata" /> returns the correct dimensions
	///     for an existing PNG file.
	/// </summary>
	[Fact]
	public void GetInfo_ExistingPngFile_ReturnsCorrectDimensions()
	{
		var path = CreateTempPng(120, 90);

		var info = _loader.GetMetadata(path);

		info.Size.Width.Should().Be(120);
		info.Size.Height.Should().Be(90);
	}

	/// <summary>
	///     Verifies that <see cref="VipsImageLoader.GetMetadata" /> throws when the file does not exist.
	/// </summary>
	[Fact]
	public void GetInfo_NonExistentFile_ThrowsVipsException()
	{
		var act = () => _loader.GetMetadata(Path.Combine(Path.GetTempPath(), "no_such_file_abc.png"));

		act.Should().Throw<VipsException>();
	}

	#endregion

	#region TryGetInfo

	/// <summary>
	///     Verifies that <see cref="VipsImageLoader.TryGetMetadata" /> returns <see langword="true" />
	///     and the correct dimensions for an existing valid file.
	/// </summary>
	[Fact]
	public void TryGetInfo_ExistingPngFile_ReturnsTrueWithCorrectDimensions()
	{
		var path = CreateTempPng(64, 48);

		var success = _loader.TryGetMetadata(path, out var info);

		success.Should().BeTrue();
		info.Size.Width.Should().Be(64);
		info.Size.Height.Should().Be(48);
	}

	/// <summary>
	///     Verifies that <see cref="VipsImageLoader.TryGetMetadata" /> returns <see langword="false" />
	///     and sets info to <see langword="null" /> when the file does not exist.
	/// </summary>
	[Fact]
	public void TryGetInfo_NonExistentFile_ReturnsFalseWithNullInfo()
	{
		var success = _loader.TryGetMetadata(
			Path.Combine(Path.GetTempPath(), "nonexistent_xyz.png"), out var info);

		success.Should().BeFalse();
		info.Should().Be(default(ImageMetadata));
	}

	/// <summary>
	///     Verifies that <see cref="VipsImageLoader.TryGetMetadata" /> returns <see langword="false" />
	///     and sets info to <see langword="null" /> when the file contains corrupt data.
	/// </summary>
	[Fact]
	public void TryGetInfo_CorruptFile_ReturnsFalseWithNullInfo()
	{
		var path = CreateCorruptFile();

		var success = _loader.TryGetMetadata(path, out var info);

		success.Should().BeFalse();
		info.Should().Be(default(ImageMetadata));
	}

	#endregion
}