/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Recipe
 * File: RecipePackageService.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Recipes;
using SlideGenerator.Infrastructure.Recipes;
using SlideGenerator.Infrastructure.Recipes.Persistence;

namespace SlideGenerator.Infrastructure.Recipes.Packaging;

/// <inheritdoc cref="IRecipePackageService" />
/// <remarks>
///     Split across <c>RecipePackageService.Export.cs</c> and <c>RecipePackageService.Import.cs</c> — this
///     file only carries the public contract and the shared dependency.
/// </remarks>
internal sealed partial class RecipePackageService(IRecipeRepository recipeRepository) : IRecipePackageService;
