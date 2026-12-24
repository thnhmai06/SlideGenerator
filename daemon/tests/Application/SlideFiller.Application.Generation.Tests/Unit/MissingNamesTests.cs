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
}
