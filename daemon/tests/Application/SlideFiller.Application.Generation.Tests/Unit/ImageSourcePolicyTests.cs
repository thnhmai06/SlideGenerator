/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation.Tests
 * File: ImageSourcePolicyTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideFiller.Application.Generation.Logic;
using Xunit;

namespace SlideFiller.Application.Generation.Tests.Unit;

/// <summary>
///     Unit tests for <see cref="ImageSourcePolicy" />: only network URLs and, when the request allows them, full
///     local paths are accepted as image sources.
/// </summary>
public sealed class ImageSourcePolicyTests
{
	/// <summary>Verifies what each cell value means, with a URL only for accepted links.</summary>
	[Theory]
	[InlineData("https://example.com/a.jpg", "Url")]
	[InlineData("http://example.com/a.jpg", "Url")]
	[InlineData("example.com/an.jpg", "Url")]
	[InlineData(" https://example.com/a.jpg ", "Url")]
	[InlineData("https://example.com:8080/a.jpg?size=2&x=a.b", "Url")]
	[InlineData("example.com:8080/a?name=an.jpg", "Url")]
	[InlineData("example.com?file=an.jpg", "Url")]
	[InlineData("ảnh.vn/thẻ.jpg", "Url")]
	[InlineData("192.168.0.1/a.jpg", "Url")]
	[InlineData("[::1]/a.jpg", "Url")]
	[InlineData("example.com", "Url")]
	[InlineData("ftp://example.com/a.jpg", "NotAPicture")]
	[InlineData("file:///C:/a.jpg", "NotAPicture")]
	[InlineData("file://server/a.jpg", "NotAPicture")]
	[InlineData("https://localhost/a.jpg", "NotAPicture")]
	[InlineData("John Smith", "NotAPicture")]
	[InlineData("abc", "NotAPicture")]
	[InlineData("an.jpg", "PathNotFull")]
	[InlineData("Ảnh thẻ.PNG", "PathNotFull")]
	[InlineData("anh\\an.jpg", "PathNotFull")]
	[InlineData("anh/an.jpg", "PathNotFull")]
	[InlineData("Ảnh thẻ/Nguyễn Văn An.jpg", "PathNotFull")]
	[InlineData("./a", "PathNotFull")]
	[InlineData("..\\a.jpg", "PathNotFull")]
	[InlineData("../example.com/a.jpg", "PathNotFull")]
	[InlineData("localhost/a.jpg", "PathNotFull")]
	[InlineData("http:/x", "NotAPicture")]
	[InlineData("N/A", "NotAPicture")]
	[InlineData("nam/nữ", "NotAPicture")]
	[InlineData("...", "NotAPicture")]
	[InlineData("C:an.jpg", "PathNotFull")]
	[InlineData("", "Blank")]
	[InlineData("   ", "Blank")]
	[InlineData(null, "Blank")]
	public void Classify_Value_ReturnsExpectedKind(string? source, string expectedKind)
	{
		var expected = Enum.Parse<ImageSourceKind>(expectedKind);

		var kind = ImageSourcePolicy.Classify(source, true, out var url);

		kind.Should().Be(expected);
		if (expected == ImageSourceKind.Url) url.Should().NotBeNull();
		else url.Should().BeNull();
	}

	/// <summary>Verifies that a full path of any system is a file only when the request allows local paths.</summary>
	[Theory]
	[InlineData("C:/x.png")]
	[InlineData("D:\\Ảnh thẻ\\an.jpg")]
	[InlineData("\\\\server\\share\\a.jpg")]
	[InlineData("//server/x.png")]
	[InlineData("/home/an/Ảnh thẻ.jpg")]
	[InlineData("  /tmp/a.jpg ")]
	public void Classify_FullPath_IsAFileOnlyWhenAllowed(string source)
	{
		ImageSourcePolicy.Classify(source, true, out var url).Should().Be(ImageSourceKind.LocalFile);
		url.Should().BeNull();
		ImageSourcePolicy.Classify(source, false, out url).Should().Be(ImageSourceKind.NotAPicture);
		url.Should().BeNull();
	}
}
