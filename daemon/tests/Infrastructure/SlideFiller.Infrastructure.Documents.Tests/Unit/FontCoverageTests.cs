/*
 * Copyright (C) 2027 Mai Thành (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents.Tests
 * File: FontCoverageTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideFiller.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.IO.Compression;
using FluentAssertions;
using SlideFiller.Infrastructure.Documents.Services;
using Syncfusion.Office;
using Xunit;

namespace SlideFiller.Infrastructure.Documents.Tests.Unit;

/// <summary>Tests for <see cref="FontCoverage" />.</summary>
public sealed class FontCoverageTests
{
	// No font has a character that Unicode has not assigned.
	private const string Undrawable = "\u0378";

	private static readonly FallbackFont[] Fallbacks = [new(0x370, 0x37F, "Arial")];

	/// <summary>Characters that no fallback font is for need none, whatever the fonts have.</summary>
	[Fact]
	public void IsComplete_CharactersOutsideTheRanges_IsTrue()
	{
		IsComplete("<a:r><a:latin typeface=\"Arial\"/><a:t>Plain \u0530</a:t></a:r>").Should().BeTrue();
	}

	/// <summary>A character that a font cannot draw is found in a text and in a bullet.</summary>
	[Theory]
	[InlineData($"<a:t>{Undrawable}</a:t>")]
	[InlineData($"<a:buChar char=\"{Undrawable}\"/>")]
	public void IsComplete_CharacterTheFontsLack_IsFalse(string xml)
	{
		IsComplete(xml).Should().BeFalse();
	}

	private static bool IsComplete(string xml)
	{
		using var content = new MemoryStream();
		using (var zip = new ZipArchive(content, ZipArchiveMode.Create, true))
		using (var writer = new StreamWriter(zip.CreateEntry("ppt/slides/slide1.xml").Open()))
		{
			writer.Write($"<a:p xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\">{xml}</a:p>");
		}

		return FontCoverage.IsComplete(content, Fallbacks, "Arial");
	}
}
