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
	///     finding does.
	/// </summary>
	public static IReadOnlyList<(string Key, Problem Problem)> In(
		(string Path, string Worksheet, IReadOnlyDictionary<ColumnIdentifier, int> Headers,
			IReadOnlySet<ColumnIdentifier> Duplicates) sheet,
		(string Path, int Slide, IReadOnlyList<string> Placeholders, IReadOnlyList<string> NotePlaceholders,
			IEnumerable<string> Pictures) template,
		IReadOnlyList<TextInstruction> texts, IReadOnlyList<ImageInstruction> images, bool fillNotes)
	{
		var found = new List<(string, Problem)>();
		var columns = texts.SelectMany(text => text.Columns).Concat(images.SelectMany(image => image.Columns));
		foreach (var column in columns.Distinct(WorksheetRows.Columns))
			if (!sheet.Headers.ContainsKey(column))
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
