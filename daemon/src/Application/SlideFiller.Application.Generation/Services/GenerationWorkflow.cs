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

using Microsoft.Extensions.Logging;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Workflows.Workflows;
using SlideFiller.Shared;
using Job = SlideFiller.Application.Workflows.Services.Job;
using Workflow = SlideFiller.Application.Workflows.Services.Workflow;

namespace SlideFiller.Application.Generation.Services;

/// <summary>Turns one request into one output presentation per worksheet, all generated in parallel.</summary>
public sealed class GenerationWorkflow : Workflow
{
	/// <summary>The persisted discriminator of this workflow.</summary>
	public const string KindName = "generation";

	private readonly ImageCacheFactory _caches;
	private readonly Lock _lock = new();
	private readonly HashSet<(Guid, int, object)> _told = [];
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
			lock (_lock)
			{
				return _images ??= _caches.Create(Id, Log);
			}
		}
	}

	/// <inheritdoc />
	public override ValueTask OnIdleAsync(bool over)
	{
		lock (_lock)
		{
			_images?.Dispose();
			_images = null;
		}

		if (over) _caches.DeleteFolder(Id, Log);
		return default;
	}

	/// <inheritdoc />
	public override ILog LogOf(Job job)
	{
		return WorkbookLog((SlideJob)job).At("job", job.Id, job.Attempt);
	}

	/// <inheritdoc />
	public override void LogFailure(Job job, Problem problem, Exception? error)
	{
		if (problem is not WorkbookProblem)
			base.LogFailure(job, problem, error);
		// A workbook several files share is told of once, on its own level.
		else if (Untold((SlideJob)job, problem))
			WorkbookLog((SlideJob)job).Write(LogLevel.Error, problem, error);
	}

	// Tells that the workbook of a job was read, once for each attempt at it.
	internal void TellOpened(SlideJob job)
	{
		var opened = new WorkbookOpened();
		if (Untold(job, opened)) WorkbookLog(job).Write(LogLevel.Information, opened);
	}

	private bool Untold(SlideJob job, object what)
	{
		var key = (job.Output.WorkbookId, AttemptAt(job), what);
		lock (_lock)
		{
			return _told.Add(key);
		}
	}

	private ILog WorkbookLog(SlideJob job)
	{
		return Log.At("workbook", job.Output.WorkbookId, AttemptAt(job));
	}

	// The attempt at a workbook is the highest one of its files.
	private int AttemptAt(SlideJob job)
	{
		return Jobs.Cast<SlideJob>()
			.Where(other => other.Output.WorkbookId == job.Output.WorkbookId)
			.Select(other => other.Attempt)
			.Append(job.Attempt)
			.Max();
	}
}
