/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Updates.Tests
 * File: ReleaseNotesTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using Xunit;

namespace SlideFiller.Domain.Updates.Tests;

/// <summary>Reading the notes of a release.</summary>
public sealed class ReleaseNotesTests
{
	/// <summary>Each group of the notes fills its own list, and the date line is read.</summary>
	[Fact]
	public void Parse_EveryGroup_FillsItsList()
	{
		var release = ReleaseNotes.Parse("""
			Date: 2026-12-23
			### Added
			- a
			* **b** `c`
			### Changed
			- d
			### Deprecated
			- e
			### Removed
			- f
			### Fixed
			- g
			### Security
			- h
			""".ReplaceLineEndings("\r\n"));

		release.Date.Should().Be(new DateTimeOffset(2026, 12, 23, 0, 0, 0, TimeSpan.Zero));
		release.Added.Should().Equal("a", "**b** `c`");
		release.Changed.Should().Equal("d");
		release.Deprecated.Should().Equal("e");
		release.Removed.Should().Equal("f");
		release.Fixed.Should().Equal("g");
		release.Security.Should().Equal("h");
	}

	/// <summary>A wrapped entry is one line; nested bullets, prose and unknown groups are left out.</summary>
	[Fact]
	public void Parse_WrappedAndForeignLines_KeepsOnlyTopLevelEntries()
	{
		var release = ReleaseNotes.Parse("""
			## [1.0.0]
			Some prose.
			### Added
			- a long
			  entry
			wrapped twice
			  - nested
			    nested wrapped

			Trailing prose.
			- second
			### Other
			- ignored
			""");

		release.Added.Should().Equal("a long entry wrapped twice", "second");
		release.Changed.Should().BeEmpty();
	}

	/// <summary>Missing or bad notes give empty lists and no date.</summary>
	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("Date: 23/12/2026\n- loose")]
	[InlineData("###\n-\n- \nDate:")]
	public void Parse_BadNotes_IsEmpty(string? markdown)
	{
		var release = ReleaseNotes.Parse(markdown);

		release.Date.Should().BeNull();
		release.Added.Concat(release.Changed).Concat(release.Fixed).Should().BeEmpty();
	}
}
