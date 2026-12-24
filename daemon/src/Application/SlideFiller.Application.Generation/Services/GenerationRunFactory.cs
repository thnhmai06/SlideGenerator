/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: GenerationRunFactory.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Domain.Workflows.Workflows;
using Workflow = SlideFiller.Application.Workflows.Services.Workflow;

namespace SlideFiller.Application.Generation.Services;

/// <summary>Rebuilds a stored generation run; its worksheets get their saved state back from the run.</summary>
internal sealed class GenerationRunFactory(IStateCodec codec, SlideServices services, ImageCacheFactory caches)
	: IWorkflowFactory
{
	/// <inheritdoc />
	public string Kind => GenerationRun.KindName;

	/// <inheritdoc />
	public Workflow Restore(WorkflowRecord record)
	{
		return new GenerationRun(record.Id, codec.Read<GenerationInput>(record.Input), services, caches);
	}

	/// <summary>Creates a new run for a request that was just planned.</summary>
	/// <param name="input">The request and its presentations.</param>
	/// <returns>A run with a new id, not yet started.</returns>
	public GenerationRun Create(GenerationInput input)
	{
		return new GenerationRun(WorkflowId.New(), input, services, caches);
	}
}