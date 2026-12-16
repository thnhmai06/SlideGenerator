/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Generation
 * File: RecipeNormalization.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Domain.Generation.Recipes;

namespace SlideGenerator.Infrastructure.Generation.Serialization;

/// <summary>
///     Repairs a deserialized <see cref="Recipe" />: System.Text.Json does not enforce nullable annotations, so a
///     stored or crafted recipe may hold <see langword="null" /> collections.
/// </summary>
internal static class RecipeNormalization
{
	extension(Recipe recipe)
	{
		/// <summary>
		///     Returns the recipe with every null collection replaced by an empty one and every null list element dropped, recursively (mappings, sources,
		///     instructions, placeholders, columns, shapes, ROI options). Members that are already non-null are kept,
		///     and a null <see cref="WorksheetSource.UsedColumns" />/<see cref="WorksheetSource.RowFilter" /> keeps its
		///     meaning (all columns / all rows). A null <see cref="Mapping.Template" /> is not repaired.
		/// </summary>
		public Recipe Normalized()
		{
			// ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
			return new Recipe([.. (recipe.Mappings ?? []).Where(m => m is not null).Select(Normalize)]);
		}
	}

	private static Mapping Normalize(Mapping mapping)
	{
		// ReSharper disable NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
		return mapping with
		{
			Sources = [.. (mapping.Sources ?? []).Where(s => s is not null)],
			Texts = [.. (mapping.Texts ?? []).Where(t => t is not null).Select(Normalize)],
			Images = [.. (mapping.Images ?? []).Where(i => i is not null).Select(Normalize)]
		};
		// ReSharper restore NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
	}

	private static TextInstruction Normalize(TextInstruction text)
	{
		// ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
		return text with { Placeholders = text.Placeholders ?? new HashSet<string>(), Columns = text.Columns ?? [] };
	}

	private static ImageInstruction Normalize(ImageInstruction image)
	{
		// ReSharper disable NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
		return image with
		{
			Shapes = image.Shapes ?? new HashSet<ShapeIdentifier>(),
			Columns = image.Columns ?? [],
			Edit = new ImageEditInstruction(image.Edit.RoiOptions ?? [])
		};
		// ReSharper restore NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
	}
}