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

using SlideFiller.Domain.Generation.Jobs;
using Mediator;
using SlideFiller.Application.Generation.Messages;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Generation.Services;

namespace SlideFiller.Application.Generation.Handlers;

/// <summary>Handles <see cref="CompileGeneration" />.</summary>
public sealed class CompileGenerationHandler(ICompiler compiler)
	: IRequestHandler<CompileGeneration, IReadOnlyList<CompiledJob>>
{
	/// <inheritdoc />
	public async ValueTask<IReadOnlyList<CompiledJob>> Handle(CompileGeneration request, CancellationToken ct)
	{
		return await compiler.CompileAsync(request.Request, ct).ConfigureAwait(false);
	}
}

/// <summary>Handles <see cref="RunGeneration" />.</summary>
public sealed class RunGenerationHandler(IGenerator generator) : IRequestHandler<RunGeneration, GenerationRun>
{
	/// <inheritdoc />
	public async ValueTask<GenerationRun> Handle(RunGeneration request, CancellationToken ct)
	{
		return (await generator.RunAsync(request.Request).ConfigureAwait(false)).Require();
	}
}
