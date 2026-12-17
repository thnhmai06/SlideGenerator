/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Generation.Tests
 * File: RecipeHandlerTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using NSubstitute;
using SlideGenerator.Application.Generation.Handlers;
using SlideGenerator.Application.Generation.Messages;
using SlideGenerator.Application.Generation.Models;
using SlideGenerator.Application.Generation.Persistence;
using SlideGenerator.Application.Generation.Ports;
using SlideGenerator.Application.Generation.Services;
using SlideGenerator.Application.Storage.Ports;
using SlideGenerator.Application.Workflows.Messages;
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Domain.Generation.Recipes;
using Xunit;

namespace SlideGenerator.Application.Generation.Tests.Unit;

/// <summary>Tests of the recipe and generation message handlers over mocked ports.</summary>
public sealed class RecipeHandlerTests
{
	private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
	private readonly IEventPublisher _events = Substitute.For<IEventPublisher>();
	private readonly IGenerationPlanner _planner = Substitute.For<IGenerationPlanner>();

	private readonly IRecipeRepository _recipes = Substitute.For<IRecipeRepository>();

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	private static RecipeEntry Entry(int id = 1)
	{
		return new RecipeEntry(id, "Deck", new Recipe([]), Now, Now);
	}

	/// <summary>A blocked start passes through with its plan and does not become an exception.</summary>
	[Fact]
	public async Task Handle_StartGenerationBlocked_PassesTheBlockedResultThrough()
	{
		var request = new Request(1, "Test", PresentationType.Pptx, Path.GetTempPath());
		StartResult blocked = new StartResult.Blocked([]);
		_planner.StartAsync(request, Arg.Any<CancellationToken>()).Returns(blocked);

		var result = await new StartGenerationHandler(_planner).Handle(new StartGeneration(request), Ct);

		result.Should().BeSameAs(blocked);
	}

	/// <summary>A preview returns the planner's jobs.</summary>
	[Fact]
	public async Task Handle_PreviewGeneration_ReturnsThePlan()
	{
		var request = new Request(1, "Test", PresentationType.Pptx, Path.GetTempPath());
		IReadOnlyList<PlannedJob> plan = [];
		_planner.PreviewAsync(request, Arg.Any<CancellationToken>()).Returns(plan);

		var result = await new PreviewGenerationHandler(_planner).Handle(new PreviewGeneration(request), Ct);

		result.Should().BeSameAs(plan);
	}

	/// <summary>Listing maps stored metadata to <see cref="RecipeInfo" />.</summary>
	[Fact]
	public async Task Handle_ListRecipes_ReturnsInfoWithoutMappings()
	{
		_recipes.ListAsync(Arg.Any<CancellationToken>()).Returns([Entry(), Entry(2)]);

		var result = await new ListRecipesHandler(_recipes).Handle(new ListRecipes(), Ct);

		result.Should().Equal(new RecipeInfo(1, "Deck", Now, Now), new RecipeInfo(2, "Deck", Now, Now));
	}

	/// <summary>An unknown recipe has no entry.</summary>
	[Fact]
	public async Task Handle_GetUnknownRecipe_ReturnsNull()
	{
		(await new GetRecipeHandler(_recipes).Handle(new GetRecipe(9), Ct)).Should().BeNull();
	}

	/// <summary>Adding stores the recipe and announces it.</summary>
	[Fact]
	public async Task Handle_AddRecipe_PublishesRecipeChanged()
	{
		var input = new RecipeInput("Deck", new Recipe([]));
		_recipes.AddAsync(input, Arg.Any<CancellationToken>()).Returns(Entry());

		var info = await new AddRecipeHandler(_recipes, _events).Handle(new AddRecipe(input), Ct);

		info.Id.Should().Be(1);
		_events.Received(1).Publish(Arg.Is<Event>(e => e is RecipeChanged && ((RecipeChanged)e).Recipe == info));
	}

	/// <summary>Updating announces the new metadata.</summary>
	[Fact]
	public async Task Handle_UpdateRecipe_PublishesRecipeChanged()
	{
		var input = new RecipeInput("Deck", new Recipe([]));
		_recipes.UpdateAsync(3, input, Arg.Any<CancellationToken>()).Returns(Entry(3));

		var info = await new UpdateRecipeHandler(_recipes, _events).Handle(new UpdateRecipe(3, input), Ct);

		info.Id.Should().Be(3);
		_events.Received(1).Publish(Arg.Is<Event>(e => e is RecipeChanged && ((RecipeChanged)e).Recipe.Id == 3));
	}

	/// <summary>Deleting announces the deletion only when something was deleted.</summary>
	[Theory]
	[InlineData(true, 1)]
	[InlineData(false, 0)]
	public async Task Handle_DeleteRecipe_PublishesRecipeDeletedOnlyWhenDeleted(bool deleted, int published)
	{
		_recipes.DeleteAsync(4, Arg.Any<CancellationToken>()).Returns(deleted);

		var result = await new DeleteRecipeHandler(_recipes, _events).Handle(new DeleteRecipe(4), Ct);

		result.Should().Be(deleted);
		_events.Received(published).Publish(Arg.Is<Event>(e => e is RecipeDeleted && ((RecipeDeleted)e).Id == 4));
	}

	/// <summary>An export path is made absolute before it reaches the package service.</summary>
	[Fact]
	public async Task Handle_ExportRecipe_PassesAnAbsolutePath()
	{
		var packages = Substitute.For<IRecipePackageService>();

		await new ExportRecipeHandler(packages).Handle(new ExportRecipe(1, "out/deck.recipe"), Ct);

		await packages.Received(1).ExportAsync(1, Path.GetFullPath("out/deck.recipe"), Arg.Any<CancellationToken>());
	}

	/// <summary>Importing uses the workspace's imported folders and announces the new recipe.</summary>
	[Fact]
	public async Task Handle_ImportRecipe_UsesWorkspaceFoldersAndPublishesRecipeChanged()
	{
		var packages = Substitute.For<IRecipePackageService>();
		var workspace = Substitute.For<IWorkspace>();
		workspace.ImportedWorkbooks.Returns("w");
		workspace.ImportedPresentations.Returns("p");
		workspace.ImportedImages.Returns("i");
		packages.ImportAsync(Path.GetFullPath("in.recipe"), ("w", "p", "i"), Arg.Any<CancellationToken>())
			.Returns(Entry(5));

		var info = await new ImportRecipeHandler(packages, workspace, _events).Handle(new ImportRecipe("in.recipe"),
			Ct);

		info.Id.Should().Be(5);
		_events.Received(1).Publish(Arg.Is<Event>(e => e is RecipeChanged && ((RecipeChanged)e).Recipe.Id == 5));
	}
}