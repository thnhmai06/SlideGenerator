/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Recipe
 * File: RecipeRepository.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Globalization;
using System.Text.Json;

namespace SlideGenerator.Application.Recipes;

/// <summary>
///     Provides persistent storage for <see cref="RecipeEntry" /> configurations.
/// </summary>
public interface IRecipeRepository
{
    /// <summary>
    ///     Inserts a new recipe row and returns its metadata.
    /// </summary>
    /// <param name="input">The recipe input containing the name and mapping data.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The <see cref="IRecipeMetadata" /> of the newly inserted row.</returns>
    Task<IRecipeMetadata> AddAsync(RecipeInput input, CancellationToken ct = default);

    /// <summary>
    ///     Retrieves a recipe entry by its id.
    /// </summary>
    /// <param name="id">The database-generated id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The <see cref="RecipeEntry" />.</returns>
    /// <exception cref="InvalidOperationException">Thrown if no recipe with the given id exists.</exception>
    Task<RecipeEntry> GetAsync(int id, CancellationToken ct = default);

    /// <summary>
    ///     Returns metadata for all stored recipe entries ordered by the most recently updated.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    Task<IReadOnlyList<IRecipeMetadata>> ListAsync(CancellationToken ct = default);

    /// <summary>
    ///     Updates an existing recipe entry.
    /// </summary>
    /// <param name="id">The database-generated id of the recipe to update.</param>
    /// <param name="input">The new name and mapping data.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The updated <see cref="IRecipeMetadata" />.</returns>
    /// <exception cref="InvalidOperationException">Thrown if no recipe with the given id exists.</exception>
    Task<IRecipeMetadata> UpdateAsync(int id, RecipeInput input, CancellationToken ct = default);

    /// <summary>
    ///     Permanently deletes a recipe entry by its id.
    /// </summary>
    /// <param name="id">The database-generated id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true" /> if a row was deleted; <see langword="false" /> if the id was not found.</returns>
    Task<bool> DeleteAsync(int id, CancellationToken ct = default);
}
