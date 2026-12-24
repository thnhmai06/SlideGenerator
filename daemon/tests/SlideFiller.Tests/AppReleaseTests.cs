/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Tests
 * File: AppReleaseTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using Xunit;

namespace SlideFiller.Tests;

/// <summary>What the program says about its own release.</summary>
public sealed class AppReleaseTests
{
	/// <summary>The date of the build wins; without a usable one the time of the program file is taken.</summary>
	[Fact]
	public void ReadDate_GivenOrNot_PrefersTheGivenDate()
	{
		var file = typeof(AppReleaseTests).Assembly.Location;
		var written = new DateTimeOffset(File.GetLastWriteTimeUtc(file));

		AppRelease.ReadDate("2026-12-23", file).Should().Be(new DateTimeOffset(2026, 12, 23, 0, 0, 0, TimeSpan.Zero));
		AppRelease.ReadDate(null, file).Should().Be(written);
		AppRelease.ReadDate("soon", file).Should().Be(written);
		AppRelease.Version.Should().NotBeEmpty().And.NotContain("+");
	}
}
