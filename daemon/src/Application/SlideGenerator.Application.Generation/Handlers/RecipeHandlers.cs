/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Generation
 * File: RecipeHandlers.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideGenerator.Application.Generation.Messages;
using SlideGenerator.Application.Generation.Models;
using SlideGenerator.Application.Generation.Persistence;
using SlideGenerator.Application.Generation.Ports;
using SlideGenerator.Application.Generation.Services;
using SlideGenerator.Application.Storage.Ports;
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Domain.Generation.Recipes;

namespace SlideGenerator.Application.Generation.Handlers;

/// <summary>Handles <see cref="PreviewGeneration" />.</summary>
public sealed class PreviewGenerationHandler(IGenerationPlanner planner)
	: IRequestHandler<PreviewGeneration, IReadOnlyList<PlannedJob>>
{
	/// <inheritdoc />
	public async ValueTask<IReadOnlyList<PlannedJob>> Handle(PreviewGeneration request, CancellationToken ct)
	{
		return await planner.PreviewAsync(request.Request, ct).ConfigureAwait(false);
	}
}

/// <summary>Handles <see cref="StartGeneration" />.</summary>
public sealed class StartGenerationHandler(IGenerationPlanner planner) : IRequestHandler<StartGeneration, StartResult>
{
	/// <inheritdoc />
	public async ValueTask<StartResult> Handle(StartGeneration request, CancellationToken ct)
	{
		return await planner.StartAsync(request.Request, ct).ConfigureAwait(false);
	}
}

/// <summary>Handles <see cref="ListRecipes" />.</summary>
public sealed class ListRecipesHandler(IRecipeRepository recipes)
	: IRequestHandler<ListRecipes, IReadOnlyList<RecipeInfo>>
{
	/// <inheritdoc />
	public async ValueTask<IReadOnlyList<RecipeInfo>> Handle(ListRecipes request, CancellationToken ct)
	{
		return [.. (await recipes.ListAsync(ct).ConfigureAwait(false)).Select(RecipeInfo.From)];
	}
}

/// <summary>Handles <see cref="GetRecipe" />.</summary>
public sealed class GetRecipeHandler(IRecipeRepository recipes) : IRequestHandler<GetRecipe, RecipeEntry?>
{
	/// <inheritdoc />
	public async ValueTask<RecipeEntry?> Handle(GetRecipe request, CancellationToken ct)
	{
		return await recipes.GetAsync(request.Id, ct).ConfigureAwait(false);
	}
}

/// <summary>Handles <see cref="AddRecipe" />.</summary>
public sealed class AddRecipeHandler(IRecipeRepository recipes, IEventPublisher events)
	: IRequestHandler<AddRecipe, RecipeInfo>
{
	/// <inheritdoc />
	public async ValueTask<RecipeInfo> Handle(AddRecipe request, CancellationToken ct)
	{
		var info = RecipeInfo.From(await recipes.AddAsync(request.Input, ct).ConfigureAwait(false));
		events.Publish(new RecipeChanged(info));
		return info;
	}
}

/// <summary>Handles <see cref="UpdateRecipe" />.</summary>
public sealed class UpdateRecipeHandler(IRecipeRepository recipes, IEventPublisher events)
	: IRequestHandler<UpdateRecipe, RecipeInfo>
{
	/// <inheritdoc />
	public async ValueTask<RecipeInfo> Handle(UpdateRecipe request, CancellationToken ct)
	{
		var info = RecipeInfo.From(await recipes.UpdateAsync(request.Id, request.Input, ct).ConfigureAwait(false));
		events.Publish(new RecipeChanged(info));
		return info;
	}
}

/// <summary>Handles <see cref="DeleteRecipe" />.</summary>
public sealed class DeleteRecipeHandler(IRecipeRepository recipes, IEventPublisher events)
	: IRequestHandler<DeleteRecipe, bool>
{
	/// <inheritdoc />
	public async ValueTask<bool> Handle(DeleteRecipe request, CancellationToken ct)
	{
		var deleted = await recipes.DeleteAsync(request.Id, ct).ConfigureAwait(false);
		if (deleted) events.Publish(new RecipeDeleted(request.Id));
		return deleted;
	}
}

/// <summary>Handles <see cref="ExportRecipe" />.</summary>
public sealed class ExportRecipeHandler(IRecipePackageService packages) : IRequestHandler<ExportRecipe>
{
	/// <inheritdoc />
	public async ValueTask<Unit> Handle(ExportRecipe request, CancellationToken ct)
	{
		await packages.ExportAsync(request.Id, Path.GetFullPath(request.Path), ct).ConfigureAwait(false);
		return Unit.Value;
	}
}

/// <summary>Handles <see cref="ImportRecipe" />.</summary>
public sealed class ImportRecipeHandler(IRecipePackageService packages, IWorkspace workspace, IEventPublisher events)
	: IRequestHandler<ImportRecipe, RecipeInfo>
{
	/// <inheritdoc />
	public async ValueTask<RecipeInfo> Handle(ImportRecipe request, CancellationToken ct)
	{
		var imported = await packages.ImportAsync(Path.GetFullPath(request.Path),
				(workspace.ImportedWorkbooks, workspace.ImportedPresentations, workspace.ImportedImages), ct)
			.ConfigureAwait(false);
		var info = RecipeInfo.From(imported);
		events.Publish(new RecipeChanged(info));
		return info;
	}
}