/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Generation
 * File: RecipeMessages.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideGenerator.Application.Generation.Models;
using SlideGenerator.Application.Workflows.Messages;
using SlideGenerator.Domain.Generation.Recipes;
using SlideGenerator.Domain.Generation.Rows;
using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Application.Generation.Messages;

/// <summary>Plans a request without starting it.</summary>
/// <param name="Request">What the user asks for.</param>
public sealed record PreviewGeneration(Request Request) : IRequest<IReadOnlyList<PlannedJob>>;

/// <summary>Starts a request as a workflow, unless something blocks it.</summary>
/// <param name="Request">What the user asks for.</param>
public sealed record StartGeneration(Request Request) : IRequest<StartResult>;

/// <summary>Lists the stored recipes.</summary>
public sealed record ListRecipes : IRequest<IReadOnlyList<RecipeInfo>>;

/// <summary>Gets a recipe with its mappings; the result is <see langword="null" /> when it is unknown.</summary>
/// <param name="Id">The recipe id.</param>
public sealed record GetRecipe(int Id) : IRequest<RecipeEntry?>;

/// <summary>Stores a new recipe.</summary>
/// <param name="Input">The recipe to store.</param>
public sealed record AddRecipe(RecipeInput Input) : IRequest<RecipeInfo>;

/// <summary>Replaces a stored recipe.</summary>
/// <param name="Id">The recipe id.</param>
/// <param name="Input">The new content.</param>
public sealed record UpdateRecipe(int Id, RecipeInput Input) : IRequest<RecipeInfo>;

/// <summary>Deletes a recipe; the result is <see langword="false" /> when it is unknown.</summary>
/// <param name="Id">The recipe id.</param>
public sealed record DeleteRecipe(int Id) : IRequest<bool>;

/// <summary>Writes a recipe and the files it uses into a <c>.recipe</c> package.</summary>
/// <param name="Id">The recipe id.</param>
/// <param name="Path">Where to write the package.</param>
public sealed record ExportRecipe(int Id, string Path) : IRequest;

/// <summary>Reads a <c>.recipe</c> package into a new recipe.</summary>
/// <param name="Path">The package file.</param>
public sealed record ImportRecipe(string Path) : IRequest<RecipeInfo>;

/// <summary>A recipe was added, updated or imported.</summary>
/// <param name="Recipe">Its metadata.</param>
public sealed record RecipeChanged(RecipeInfo Recipe) : Event;

/// <summary>A recipe was deleted.</summary>
/// <param name="Id">The recipe id.</param>
public sealed record RecipeDeleted(int Id) : Event;

/// <summary>Live progress of one row of a job: not persisted, only published.</summary>
/// <param name="Id">The workflow id.</param>
/// <param name="Job">The job index.</param>
/// <param name="Row">The 1-based row number in the source sheet.</param>
/// <param name="Status">What happens to the row.</param>
/// <param name="Stage">The sub-action in progress, if any.</param>
/// <param name="Note">A detail such as the URL being downloaded.</param>
public sealed record RowProgressed(WorkflowId Id, int Job, int Row, RowStatus Status, RowStage Stage, string? Note)
	: Event;