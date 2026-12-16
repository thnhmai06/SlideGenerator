/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Generation
 * File: SqliteRecipeRepository.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SlideGenerator.Application.Generation.Persistence;
using SlideGenerator.Domain.Generation.Recipes;
using SlideGenerator.Infrastructure.Generation.Serialization;
using SlideGenerator.Infrastructure.Generation.Services;

namespace SlideGenerator.Infrastructure.Generation.Persistence;

/// <summary>
///     SQLite-backed implementation of <see cref="IRecipeRepository" />.
///     Creates a short-lived connection per CRUD operation; no shared long-lived connection.
///     Package export/import lives in <see cref="RecipePackageService" /> instead — this type is CRUD-only.
/// </summary>
internal sealed class SqliteRecipeRepository(IDbContextFactory<RecipesDbContext> factory) : IRecipeRepository
{
	/// <inheritdoc />
	public async Task<IRecipeMetadata> AddAsync(RecipeInput input, CancellationToken ct = default)
	{
		var now = DbFormatUtc(DateTimeOffset.UtcNow);
		await using var db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);
		var row = new RecipeRow
		{
			Name = input.Name,
			Recipe = JsonSerializer.Serialize(input.Recipe, RecipePackageFormat.Data.Recipe.Format),
			CreatedTimestamp = now,
			UpdatedTimestamp = now
		};
		db.Recipes.Add(row);
		await db.SaveChangesAsync(ct).ConfigureAwait(false);
		var ts = DateTimeOffset.Parse(now, CultureInfo.InvariantCulture,
			DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
		return new RecipeEntry(row.Id, input.Name, input.Recipe, ts, ts);
	}

	/// <inheritdoc />
	public async Task<RecipeEntry?> GetAsync(int id, CancellationToken ct = default)
	{
		await using var db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);
		var row = await db.Recipes.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct).ConfigureAwait(false);
		return row is null ? null : DbReadEntry(row);
	}

	/// <inheritdoc />
	public async Task<IReadOnlyList<IRecipeMetadata>> ListAsync(CancellationToken ct = default)
	{
		await using var db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);
		// The Recipe column is not read: a row with unreadable JSON must still be listed.
		var rows = await db.Recipes.AsNoTracking()
			.OrderByDescending(r => r.UpdatedTimestamp).ThenByDescending(r => r.CreatedTimestamp)
			.ThenByDescending(r => r.Id)
			.Select(r => new { r.Id, r.Name, r.CreatedTimestamp, r.UpdatedTimestamp })
			.ToListAsync(ct).ConfigureAwait(false);
		return
		[
			.. rows.Select(r => new RecipeMetadata(
				r.Id, r.Name, ParseUtc(r.CreatedTimestamp), ParseUtc(r.UpdatedTimestamp)))
		];
	}

	/// <inheritdoc />
	public async Task<IRecipeMetadata> UpdateAsync(int id, RecipeInput input, CancellationToken ct = default)
	{
		var now = DbFormatUtc(DateTimeOffset.UtcNow);
		var json = JsonSerializer.Serialize(input.Recipe, RecipePackageFormat.Data.Recipe.Format);
		await using var db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);
		var affected = await db.Recipes.Where(r => r.Id == id).ExecuteUpdateAsync(u => u
			.SetProperty(r => r.Name, input.Name)
			.SetProperty(r => r.Recipe, json)
			.SetProperty(r => r.UpdatedTimestamp, now), ct).ConfigureAwait(false);
		if (affected == 0) throw new InvalidOperationException($"Recipe {id} not found.");
		return await GetAsync(id, ct).ConfigureAwait(false)
		       ?? throw new InvalidOperationException($"Recipe {id} not found.");
	}

	/// <inheritdoc />
	public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
	{
		await using var db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);
		return await db.Recipes.Where(r => r.Id == id).ExecuteDeleteAsync(ct).ConfigureAwait(false) > 0;
	}

	#region Helpers

	private static string DbFormatUtc(DateTimeOffset value)
	{
		return value.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ",
			CultureInfo.InvariantCulture);
	}

	private static RecipeEntry DbReadEntry(RecipeRow row)
	{
		Recipe graph;
		try
		{
			graph = JsonSerializer.Deserialize<Recipe>(row.Recipe, RecipePackageFormat.Data.Recipe.Format) ??
			        new Recipe([]);
		}
		catch (JsonException ex)
		{
			// Never read it as an empty recipe: saving that would destroy the stored text.
			throw new InvalidDataException($"The stored recipe {row.Id} is not valid JSON.", ex);
		}

		// A row whose JSON omits collections reads back with empty ones, never null.
		graph = graph.Normalized();

		return new RecipeEntry(row.Id, row.Name, graph, ParseUtc(row.CreatedTimestamp), ParseUtc(row.UpdatedTimestamp));
	}

	private static DateTimeOffset ParseUtc(string value)
	{
		return DateTimeOffset.Parse(value, CultureInfo.InvariantCulture,
			DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
	}

	#endregion
}

/// <summary>The identity and timestamps of a stored recipe, read without its JSON.</summary>
internal sealed record RecipeMetadata(int Id, string Name, DateTimeOffset Created, DateTimeOffset Updated)
	: IRecipeMetadata;
