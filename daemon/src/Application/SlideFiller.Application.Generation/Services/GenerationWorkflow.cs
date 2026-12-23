/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: GenerationWorkflow.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Application.Generation.Logic;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Domain.Workflows.Workflows;
using Workflow = SlideFiller.Application.Workflows.Services.Workflow;

namespace SlideFiller.Application.Generation.Services;

/// <summary>Turns one request into one output presentation per worksheet, all generated in parallel.</summary>
public sealed class GenerationWorkflow : Workflow
{
	/// <summary>The persisted discriminator of this workflow.</summary>
	public const string KindName = "generation";

	private readonly ImageCacheFactory _caches;
	private readonly Lock _imagesLock = new();
	private ImageCache? _images;

	internal GenerationWorkflow(WorkflowId id, GenerationInput input, SlideServices services, ImageCacheFactory caches)
		: base(id, input.Request.Name, KindName, input)
	{
		Input = input;
		_caches = caches;
		foreach (var output in input.Outputs) Add(new SlideJob(output, services));
	}

	/// <summary>What was requested.</summary>
	public new GenerationInput Input { get; }

	/// <summary>The jobs, one per output, in queue order.</summary>
	public IReadOnlyList<SlideJob> Slides => [.. Jobs.Cast<SlideJob>()];

	/// <summary>The downloads shared by the jobs that are at work.</summary>
	internal ImageCache Images
	{
		get
		{
			lock (_imagesLock)
			{
				return _images ??= _caches.Create(Id, new RunLogger(Log));
			}
		}
	}

	/// <inheritdoc />
	public override ValueTask OnIdleAsync(bool over)
	{
		lock (_imagesLock)
		{
			_images?.Dispose();
			_images = null;
		}

		if (over) _caches.DeleteFolder(Id, new RunLogger(Log));
		return default;
	}
}