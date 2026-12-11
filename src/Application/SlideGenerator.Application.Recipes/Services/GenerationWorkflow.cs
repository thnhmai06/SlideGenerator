/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Recipes
 * File: GenerationWorkflow.cs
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

namespace SlideGenerator.Application.Recipes.Services;

/// <summary>Turns one request into one output presentation per worksheet, all generated in parallel.</summary>
public sealed class GenerationWorkflow : Workflow
{
	private readonly ImageCacheFactory _caches;
	private ImageCache? _images;

	internal GenerationWorkflow(WorkflowId id, GenerationInput input, SlideServices services, ImageCacheFactory caches)
		: base(id, input.Request.Name)
	{
		Input = input;
		_caches = caches;
		Slides = [.. input.Outputs.Select(output => Add(new SlideJob(output, services)))];
	}

	/// <summary>What was requested.</summary>
	public GenerationInput Input { get; }

	/// <summary>The jobs, one per output; none depends on another.</summary>
	public IReadOnlyList<SlideJob> Slides { get; }

	/// <inheritdoc />
	public override string Kind => KindName;

	/// <summary>The persisted discriminator of this workflow.</summary>
	public const string KindName = "generation";

	/// <summary>The downloads shared by the jobs of the current run.</summary>
	internal ImageCache Images => _images ?? throw new InvalidOperationException("The workflow is not running.");

	/// <inheritdoc />
	protected override string SerializeInput(IStateCodec codec)
	{
		return codec.Write(Input);
	}

	/// <inheritdoc />
	protected override ValueTask OnRunStartingAsync(CancellationToken ct)
	{
		_images = _caches.Create(Id);
		return default;
	}

	/// <inheritdoc />
	protected override ValueTask OnRunEndedAsync()
	{
		_images?.Dispose();
		_images = null;
		return default;
	}

	/// <inheritdoc />
	protected override ValueTask OnFinishedAsync()
	{
		_caches.DeleteFolder(Id);
		return default;
	}
}
