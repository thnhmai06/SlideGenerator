/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: MissingNames.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Application.Documents.Logic;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Shared;

namespace SlideFiller.Application.Generation.Logic;

/// <summary>Finds what a recipe names that a worksheet or a template slide lacks, or does not tell apart.</summary>
internal static class MissingNames
{
	/// <summary>
	///     Returns each finding once, however many instructions name it, with a key that stays the same as long as the
	///     finding does. A column the worksheet lacks is a finding only when it lacks every column of an instruction
	///     that names it.
	/// </summary>
	public static IReadOnlyList<(string Key, Problem Problem)> In(
		(string Path, string Worksheet, IReadOnlyDictionary<ColumnIdentifier, int> Headers,
			IReadOnlySet<ColumnIdentifier> Duplicates) sheet,
		(string Path, int Slide, IReadOnlyList<string> Placeholders, IReadOnlyList<string> NotePlaceholders,
			IEnumerable<string> Pictures) template,
		IReadOnlyList<TextInstruction> texts, IReadOnlyList<ImageInstruction> images, bool fillNotes)
	{
		var found = new List<(string, Problem)>();
		var instructions = texts.Select(text => text.Columns).Concat(images.Select(image => image.Columns)).ToList();
		// The columns of an instruction are alternatives: one that is there is enough.
		var missing = instructions.Where(named => !named.Any(sheet.Headers.ContainsKey)).SelectMany(named => named)
			.ToHashSet(WorksheetRows.Columns);
		foreach (var column in instructions.SelectMany(named => named).Distinct(WorksheetRows.Columns))
			if (missing.Contains(column))
				found.Add(($"Column:{column.Name}",
					new WorksheetProblem.ColumnNotFound(sheet.Path, sheet.Worksheet, column.Name)));
			else if (sheet.Duplicates.Contains(column))
				found.Add(($"Duplicate:{column.Name}",
					new WorksheetProblem.DuplicateColumn(sheet.Path, sheet.Worksheet, column.Name)));

		var pictures = template.Pictures.ToHashSet();
		foreach (var shape in images.SelectMany(image => image.Shapes).Select(shape => shape.Name).Distinct())
			if (!pictures.Contains(shape))
				found.Add(($"Shape:{shape}", new TemplateProblem.ShapeNotFound(template.Path, template.Slide, shape)));

		// Placeholders are matched ignoring case, as the text engine does.
		var written = template.Placeholders.Concat(fillNotes ? template.NotePlaceholders : [])
			.ToHashSet(StringComparer.OrdinalIgnoreCase);
		foreach (var placeholder in texts.SelectMany(text => text.Placeholders).Distinct(StringComparer.OrdinalIgnoreCase))
			if (!written.Contains(placeholder))
				found.Add(($"Placeholder:{placeholder}",
					new TemplateProblem.PlaceholderNotFound(template.Path, template.Slide, placeholder)));

		return found;
	}
}
