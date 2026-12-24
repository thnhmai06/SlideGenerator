/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: GenerationRun.cs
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

/// <summary>Turns one request into one presentation per worksheet, all generated in parallel.</summary>
public sealed class GenerationRun : Workflow
{
	/// <summary>The persisted discriminator of this run.</summary>
	public const string KindName = "generation";

	private readonly ImageCacheFactory _caches;
	private readonly Lock _lock = new();
	private readonly WorksheetServices _services;
	private readonly string _working;
	private readonly HashSet<(string, int, object)> _told = [];
	private ImageCache? _images;

	internal GenerationRun(GenerationInput input, WorksheetServices services, ImageCacheFactory caches)
		: base(input.Request.Name, KindName, input)
	{
		Input = input;
		_caches = caches;
		_services = services;
		_working = Path.Combine(services.Workspace.WorkingRoot, Naming.FolderName(Name));
		// The folder forms of two names can be the same, so the later one is numbered: from the input alone, so a
		// restored run finds its folders again.
		var folders = Naming.Unique([.. input.Presentations.Select(output =>
			Path.Combine(Naming.FolderName(output.WorkbookName), Naming.FolderName(output.Name)))]);
		foreach (var (output, folder) in input.Presentations.Zip(folders))
			Add(new WorksheetJob(output, Path.Combine(_working, folder), services));
	}

	/// <summary>What was requested.</summary>
	public new GenerationInput Input { get; }

	/// <summary>The worksheets, one per output, in queue order.</summary>
	public IReadOnlyList<WorksheetJob> Worksheets => [.. Jobs.Cast<WorksheetJob>()];

	/// <summary>The downloads shared by the worksheets that are at work.</summary>
	internal ImageCache Images
	{
		get
		{
			lock (_lock)
			{
				return _images ??= _caches.Create(Name, Log);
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

		if (!over) return default;

		_caches.DeleteFolder(Name, Log);
		if (Jobs.Any(job => ((WorksheetJob)job).IsCutOff)) return default;

		try
		{
			if (_services.Files.DirectoryExists(_working)) _services.Files.DeleteDirectory(_working, true);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			Log.Write(LogLevel.Warning, $"Failed to remove working folder '{_working}'.", ex);
		}

		return default;
	}

	/// <inheritdoc />
	public override ILog LogOf(Job job)
	{
		return WorkbookLog((WorksheetJob)job).At("worksheet", ((WorksheetJob)job).Plan.Name, job.Attempt);
	}

	/// <inheritdoc />
	public override void LogFailure(Job job, Problem problem, Exception? error)
	{
		if (problem is not WorkbookProblem)
			base.LogFailure(job, problem, error);
		// A workbook several files share is told of once, on its own level.
		else if (Untold((WorksheetJob)job, problem))
			WorkbookLog((WorksheetJob)job).Write(LogLevel.Error, problem, error);
	}

	// Tells that the workbook of a worksheet was read, once for each attempt at it.
	internal void TellOpened(WorksheetJob job)
	{
		var opened = new WorkbookOpened();
		if (Untold(job, opened)) WorkbookLog(job).Write(LogLevel.Information, opened);
	}

	private bool Untold(WorksheetJob job, object what)
	{
		var key = (job.Plan.WorkbookName, AttemptAt(job), what);
		lock (_lock)
		{
			return _told.Add(key);
		}
	}

	private ILog WorkbookLog(WorksheetJob job)
	{
		return Log.At("workbook", job.Plan.WorkbookName, AttemptAt(job));
	}

	// The attempt at a workbook is the highest one of its files.
	private int AttemptAt(WorksheetJob job)
	{
		return Jobs.Cast<WorksheetJob>()
			.Where(other => other.Plan.WorkbookName == job.Plan.WorkbookName)
			.Select(other => other.Attempt)
			.Append(job.Attempt)
			.Max();
	}
}
