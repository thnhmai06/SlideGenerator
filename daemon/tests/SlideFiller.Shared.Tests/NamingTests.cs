/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Shared.Tests
 * File: NamingTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text;
using FluentAssertions;
using Xunit;

namespace SlideFiller.Shared.Tests;

/// <summary>
///     Unit tests for the <see cref="Naming" /> utility class, covering file name sanitization logic.
/// </summary>
public sealed class NamingTests
{
	#region SanitizeFileName

	/// <summary>
	///     Verifies that <see cref="Naming.SanitizeFileName" /> returns the specified
	///     <paramref name="defaultValue" /> when the input is <see langword="null" />, empty, or whitespace.
	/// </summary>
	[Theory]
	[InlineData(null, "fallback", "fallback")]
	[InlineData("", "fallback", "fallback")]
	[InlineData("   ", "fallback", "fallback")]
	public void NormalizeFileName_NullOrWhitespace_ReturnsDefaultValue(
		string? input, string defaultValue, string expected)
	{
		var result = Naming.SanitizeFileName(input, defaultValue);

		result.Should().Be(expected);
	}

	/// <summary>
	///     Verifies that <see cref="Naming.SanitizeFileName" /> returns an empty string
	///     when the input is <see langword="null" /> or empty and no explicit default value is supplied.
	/// </summary>
	[Theory]
	[InlineData(null)]
	[InlineData("")]
	public void NormalizeFileName_NullOrEmptyNoDefault_ReturnsEmpty(string? input)
	{
		var result = Naming.SanitizeFileName(input);

		result.Should().BeEmpty();
	}

	/// <summary>
	///     Verifies that <see cref="Naming.SanitizeFileName" /> replaces characters that are
	///     invalid in file names (as determined by <see cref="Path.GetInvalidFileNameChars" />) with underscores.
	/// </summary>
	[Theory]
	[InlineData("file<name>", "file_name")]
	[InlineData("C:/path/to/file", "C_path_to_file")]
	[InlineData("name:copy", "name_copy")]
	[InlineData("report|2026", "report_2026")]
	public void NormalizeFileName_ContainsInvalidChars_ReplacesWithUnderscore(string input, string expected)
	{
		var result = Naming.SanitizeFileName(input);

		result.Should().Be(expected);
	}

	/// <summary>
	///     Verifies that <see cref="Naming.SanitizeFileName" /> returns the input unchanged
	///     when it contains only valid file name characters.
	/// </summary>
	[Fact]
	public void NormalizeFileName_OnlyValidChars_ReturnedUnchanged()
	{
		const string input = "valid-file_name 123.txt";

		var result = Naming.SanitizeFileName(input);

		result.Should().Be(input);
	}

	/// <summary>
	///     Verifies that <see cref="Naming.SanitizeFileName" /> returns the specified default value
	///     when the entire input consists of invalid characters, leaving an empty normalized string.
	/// </summary>
	[Fact]
	public void NormalizeFileName_AllInvalidChars_ReturnsDefaultValue()
	{
		var allInvalid = new string(Path.GetInvalidFileNameChars());
		const string defaultValue = "fallback";

		var result = Naming.SanitizeFileName(allInvalid, defaultValue);

		result.Should().Be(defaultValue);
	}

	/// <summary>
	///     Verifies that <see cref="Naming.SanitizeFileName" /> trims surrounding whitespace
	///     from the input before processing.
	/// </summary>
	[Fact]
	public void NormalizeFileName_SurroundingWhitespace_Trimmed()
	{
		var result = Naming.SanitizeFileName("  report.xlsx  ");

		result.Should().Be("report.xlsx");
	}

	#endregion

	/// <summary>Names that differ only in case or in how accents are composed are one name.</summary>
	[Fact]
	public void Names_DifferingInCaseOrComposition_AreEqual()
	{
		Naming.Names.Equals("Đợt một", "đợt MỘT".Normalize(NormalizationForm.FormD)).Should().BeTrue();
		Naming.Names.Equals("Lop10A", "Lop10B").Should().BeFalse();
	}

	/// <summary>A folder is named so that every system can hold it.</summary>
	[Theory]
	[InlineData("a/b:c?", "a_b_c_")]
	[InlineData("kỳ 2. . ", "kỳ 2")]
	[InlineData("con", "_con")]
	[InlineData("COM1.old", "_COM1.old")]
	[InlineData("...", "_")]
	public void FolderName_AnyName_IsAllowedEverywhere(string name, string folder)
	{
		Naming.FolderName(name).Should().Be(folder);
	}

	/// <summary>A long name is cut to sixty characters.</summary>
	[Fact]
	public void FolderName_LongName_HasSixtyCharacters()
	{
		Naming.FolderName(new string('a', 61)).Should().HaveLength(60);
	}

	/// <summary>Later equal names are numbered, past a name another item has by itself.</summary>
	[Fact]
	public void Unique_RepeatedName_SkipsTheNumberThatIsTaken()
	{
		Naming.Unique(["X", "x", "X (1)", "X"]).Should().Equal("X", "x (2)", "X (1)", "X (3)");
	}
}
