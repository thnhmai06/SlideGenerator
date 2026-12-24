/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation.Tests
 * File: MissingNamesTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideFiller.Application.Documents.Logic;
using SlideFiller.Application.Generation.Logic;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Recipes;
using Xunit;

namespace SlideFiller.Application.Generation.Tests.Unit;

/// <summary>Tests of what is reported when a recipe names something the files lack.</summary>
public sealed class MissingNamesTests
{
	/// <summary>A placeholder that is only in the speaker notes counts as there only when the notes are filled.</summary>
	[Theory]
	[InlineData(true, false)]
	[InlineData(false, true)]
	public void In_PlaceholderOnlyInNotes_IsMissingUnlessNotesAreFilled(bool fillNotes, bool missing)
	{
		var name = new ColumnIdentifier("Name");

		var found = MissingNames.In(
			("book.xlsx", "Sheet", new Dictionary<ColumnIdentifier, int>(WorksheetRows.Columns) { [name] = 0 },
				new HashSet<ColumnIdentifier>()),
			("template.pptx", 2, [], ["name"], []),
			[new TextInstruction(new HashSet<string> { "Name" }, [name])], [], fillNotes);

		found.Select(item => item.Problem).Should().Equal(missing
			? [new TemplateProblem.PlaceholderNotFound("template.pptx", 2, "Name")]
			: Array.Empty<TemplateProblem>());
	}

	/// <summary>A column an instruction names is not warned of while another of its columns is in the worksheet.</summary>
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void In_OneColumnOfInstructionPresent_ReportsNothing(bool image)
	{
		Columns(["Ten"], image, ["HoTen", "Ten"]).Should().BeEmpty();
	}

	/// <summary>Every column of an instruction is warned of when the worksheet has none of them.</summary>
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void In_NoColumnOfInstructionPresent_ReportsEach(bool image)
	{
		Columns(["Lop"], image, ["HoTen", "Ten"]).Should().Equal("Column:HoTen", "Column:Ten");
	}

	/// <summary>
	///     A column shared by two instructions is warned of once when only one of them is left with no column.
	/// </summary>
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void In_SharedColumnLeavesOneInstructionEmpty_ReportsItOnce(bool image)
	{
		Columns(["Ten"], image, ["HoTen", "Ten"], ["HoTen"], ["hoten"]).Should().Equal("Column:HoTen");
	}

	/// <summary>An image instruction with only a fallback picture names no column, so none is warned of.</summary>
	[Fact]
	public void In_InstructionWithoutColumns_ReportsNothing()
	{
		Columns(["Ten"], true, []).Should().BeEmpty();
	}

	/// <summary>The keys found when each list of columns is one text or one image instruction.</summary>
	private static IEnumerable<string> Columns(string[] headers, bool image, params string[][] instructions)
	{
		var columns = instructions
			.Select(names => names.Select(name => new ColumnIdentifier(name)).ToArray()).ToArray();
		return MissingNames.In(
			("book.xlsx", "Sheet",
				headers.ToDictionary(name => new ColumnIdentifier(name), _ => 0, WorksheetRows.Columns),
				new HashSet<ColumnIdentifier>()),
			("template.pptx", 2, [], [], []),
			image ? [] : [.. columns.Select(named => new TextInstruction(new HashSet<string>(), named))],
			image
				?
				[
					.. columns.Select(named => new ImageInstruction(new HashSet<ShapeIdentifier>(), named,
						new ImageEditInstruction([]), null))
				]
				: [],
			false).Select(item => item.Key);
	}
}
