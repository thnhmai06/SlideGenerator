/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation.Tests
 * File: GenerationHandlerTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using NSubstitute;
using SlideFiller.Application.Generation.Handlers;
using SlideFiller.Application.Generation.Messages;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Generation.Services;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Generation.Recipes;
using Xunit;

namespace SlideFiller.Application.Generation.Tests.Unit;

/// <summary>Tests of the generation message handlers over a mocked planner.</summary>
public sealed class GenerationHandlerTests
{
	private readonly IGenerationPlanner _planner = Substitute.For<IGenerationPlanner>();

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	/// <summary>A blocked start passes through with its plan and does not become an exception.</summary>
	[Fact]
	public async Task Handle_StartGenerationBlocked_PassesTheBlockedResultThrough()
	{
		var request = new Request(new Recipe([]), "Test", PresentationType.Pptx, Path.GetTempPath());
		StartResult blocked = new StartResult.Blocked([]);
		_planner.StartAsync(request, Arg.Any<CancellationToken>()).Returns(blocked);

		var result = await new StartGenerationHandler(_planner).Handle(new StartGeneration(request), Ct);

		result.Should().BeSameAs(blocked);
	}

	/// <summary>A preview returns the planner's jobs.</summary>
	[Fact]
	public async Task Handle_PreviewGeneration_ReturnsThePlan()
	{
		var request = new Request(new Recipe([]), "Test", PresentationType.Pptx, Path.GetTempPath());
		IReadOnlyList<PlannedJob> plan = [];
		_planner.PreviewAsync(request, Arg.Any<CancellationToken>()).Returns(plan);

		var result = await new PreviewGenerationHandler(_planner).Handle(new PreviewGeneration(request), Ct);

		result.Should().BeSameAs(plan);
	}
}
