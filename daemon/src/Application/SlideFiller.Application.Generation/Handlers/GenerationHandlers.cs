/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: GenerationHandlers.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideFiller.Application.Generation.Messages;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Generation.Services;

namespace SlideFiller.Application.Generation.Handlers;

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
