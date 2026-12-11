/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Recipes
 * File: GenerationWorkflowFactory.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Recipes.Models;
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Domain.Workflows.Workflows;
using Workflow = SlideGenerator.Application.Workflows.Services.Workflow;

namespace SlideGenerator.Application.Recipes.Services;

/// <summary>Rebuilds a stored generation workflow; its jobs get their saved state back from the workflow.</summary>
internal sealed class GenerationWorkflowFactory(IStateCodec codec, SlideServices services, ImageCacheFactory caches)
	: IWorkflowFactory
{
	/// <inheritdoc />
	public string Kind => GenerationWorkflow.KindName;

	/// <summary>Creates a new workflow for a request that was just planned.</summary>
	/// <param name="input">The request and its outputs.</param>
	/// <returns>A workflow with a new id, not yet started.</returns>
	public GenerationWorkflow Create(GenerationInput input)
	{
		return new GenerationWorkflow(WorkflowId.New(), input, services, caches);
	}

	/// <inheritdoc />
	public Workflow Restore(WorkflowRecord record)
	{
		return new GenerationWorkflow(record.Id, codec.Read<GenerationInput>(record.Input), services, caches);
	}
}
