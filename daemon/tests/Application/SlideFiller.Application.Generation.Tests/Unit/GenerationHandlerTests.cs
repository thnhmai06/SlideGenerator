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

using SlideFiller.Domain.Generation.Jobs;
using FluentAssertions;
using NSubstitute;
using SlideFiller.Application.Generation.Handlers;
using SlideFiller.Application.Generation.Messages;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Generation.Services;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Domain.Workflows.Workflows;
using SlideFiller.Shared;
using Xunit;

namespace SlideFiller.Application.Generation.Tests.Unit;

/// <summary>Tests of the generation message handlers.</summary>
public sealed class GenerationHandlerTests
{
	private static readonly GenerationRequest Request =
		new("Test", Path.GetTempPath(), OutputType.Pptx, false, false, new Recipe([]));

	private readonly IGenerator _generator = Substitute.For<IGenerator>();

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	/// <summary>A started run is answered with its id.</summary>
	[Fact]
	public async Task Handle_RunGenerationStarted_ReturnsTheRun()
	{
		var run = new GenerationRun(WorkflowId.New());
		_generator.RunAsync(Request).Returns(run);

		var result = await new RunGenerationHandler(_generator).Handle(new RunGeneration(Request), Ct);

		result.Should().Be(run);
	}

	/// <summary>A run that was not started fails the request with the findings.</summary>
	[Fact]
	public async Task Handle_RunGenerationBlocked_ThrowsTheProblem()
	{
		Result<GenerationRun> failed = new CompileFailed([]);
		_generator.RunAsync(Request).Returns(failed);

		var act = async () => await new RunGenerationHandler(_generator).Handle(new RunGeneration(Request), Ct);

		(await act.Should().ThrowAsync<ProblemException>()).Which.Problem.Should().BeOfType<CompileFailed>();
	}
}
