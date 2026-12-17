/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Generation
 * File: RecipeInfo.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Domain.Generation.Recipes;

namespace SlideGenerator.Application.Generation.Models;

/// <summary>The identity and dates of a recipe, without its mappings.</summary>
/// <param name="Id">The recipe id.</param>
/// <param name="Name">The display name.</param>
/// <param name="Created">When it was created.</param>
/// <param name="Updated">When it was last changed.</param>
public sealed record RecipeInfo(int Id, string Name, DateTimeOffset Created, DateTimeOffset Updated)
{
	/// <summary>Copies the metadata of a stored recipe.</summary>
	/// <param name="metadata">The stored recipe's metadata.</param>
	public static RecipeInfo From(IRecipeMetadata metadata)
	{
		return new RecipeInfo(metadata.Id, metadata.Name, metadata.Created, metadata.Updated);
	}
}