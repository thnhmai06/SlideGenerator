/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Generation
 * File: GenerationPlanner.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.Logging;
using SlideGenerator.Application.Generation.Models;
using SlideGenerator.Application.Generation.Persistence;
using SlideGenerator.Application.Storage.Ports;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Domain.Generation.Jobs;
using SlideGenerator.Domain.Generation.Recipes;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;
using SlideGenerator.Shared;

namespace SlideGenerator.Application.Generation.Services;

/// <summary>Plans a request into output files, tells what would block it, and starts it when nothing does.</summary>
public interface IGenerationPlanner
{
	/// <summary>Plans a request without starting it. Cheap checks only: no workbook or presentation is opened.</summary>
	/// <param name="request">What the user asks for.</param>
	/// <param name="ct">Cancels the lookup of the recipe.</param>
	/// <returns>One entry per output file, with its conflict and problem.</returns>
	Task<IReadOnlyList<PlannedJob>> PreviewAsync(Request request, CancellationToken ct = default);

	/// <summary>Starts a request, unless a planned job cannot run or two jobs write the same file.</summary>
	/// <param name="request">What the user asks for.</param>
	/// <param name="ct">Cancels the wait for the lock and the lookup of the recipe.</param>
	/// <returns>The new workflow, or the plan with what blocks it.</returns>
	Task<StartResult> StartAsync(Request request, CancellationToken ct = default);
}

/// <inheritdoc cref="IGenerationPlanner" />
internal sealed class GenerationPlanner(
	IRecipeRepository recipes,
	Runtime runtime,
	GenerationWorkflowFactory factory,
	IFileStore files,
	ILogger<GenerationPlanner> logger) : IGenerationPlanner
{
	private readonly SemaphoreSlim _startLock = new(1, 1);

	/// <summary>Plans a request without starting it. Cheap checks only: no workbook or presentation is opened.</summary>
	/// <param name="request">What the user asks for.</param>
	/// <param name="ct">Cancels the lookup of the recipe.</param>
	/// <returns>One entry per output file, with its conflict and problem.</returns>
	public async Task<IReadOnlyList<PlannedJob>> PreviewAsync(Request request, CancellationToken ct = default)
	{
		return Plan(await BuildOutputsAsync(request, ct).ConfigureAwait(false));
	}

	/// <summary>
	///     Starts a request, unless a planned job cannot run or two jobs write the same file. Calls are serialized,
	///     so two concurrent requests cannot both pass the conflict check.
	/// </summary>
	/// <param name="request">What the user asks for.</param>
	/// <param name="ct">Cancels the wait for the lock and the lookup of the recipe.</param>
	/// <returns>The new workflow, or the plan with what blocks it.</returns>
	public async Task<StartResult> StartAsync(Request request, CancellationToken ct = default)
	{
		var outputs = await BuildOutputsAsync(request, ct).ConfigureAwait(false);

		await _startLock.WaitAsync(ct).ConfigureAwait(false);
		try
		{
			var planned = Plan(outputs);
			if (planned.Any(job => job.IsBlocked)) return new StartResult.Blocked(planned);

			var workflow = await runtime.StartAsync(factory.Create(new GenerationInput(request, outputs)))
				.ConfigureAwait(false);
			logger.LogInformation("Request started | WorkflowId: {WorkflowId} | Jobs: {Count}", workflow.Id,
				outputs.Count);
			return new StartResult.Started(workflow.Id);
		}
		finally
		{
			_startLock.Release();
		}
	}

	private async Task<IReadOnlyList<OutputPlan>> BuildOutputsAsync(Request request, CancellationToken ct)
	{
		var entry = await recipes.GetAsync(request.RecipeId, ct).ConfigureAwait(false)
		            ?? throw new InvalidOperationException($"Recipe {request.RecipeId} not found.");

		return WithUniquePaths(
		[
			.. entry.Recipe.Mappings.SelectMany(mapping => mapping.Sources.Select(source => new OutputPlan(
				source,
				mapping.Template,
				mapping.Texts,
				mapping.Images,
				BuildOutputPath(request, source.Workbook.Path, source.Worksheet.Name),
				request.AllowLocalPaths)))
		]);
	}

	/// <summary>
	///     Gives every output its own path: the first keeps its name, later ones get <c> (1)</c>, <c> (2)</c> in recipe
	///     order. A numbered name never takes the name another output has by itself, nor that of a file already on disk.
	/// </summary>
	private IReadOnlyList<OutputPlan> WithUniquePaths(IReadOnlyList<OutputPlan> outputs)
	{
		var reserved = outputs.Select(output => output.OutputPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
		var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		return
		[
			.. outputs.Select(output => used.Add(output.OutputPath)
				? output
				: output with { OutputPath = Number(output.OutputPath) })
		];

		string Number(string path)
		{
			var stem = Path.Combine(Path.GetDirectoryName(path)!, Path.GetFileNameWithoutExtension(path));
			for (var number = 1;; number++)
			{
				var candidate = $"{stem} ({number}){Path.GetExtension(path)}";
				if (reserved.Add(candidate) && !files.FileExists(candidate)) return candidate;
			}
		}
	}

	private static string BuildOutputPath(Request request, string bookPath, string sheetName)
	{
		var bookName = Path.GetFileNameWithoutExtension(bookPath);
		var outputFileName = $"{Naming.SanitizeFileName(sheetName)}{request.OutputType.ToExtension()}";
		return Path.Combine(request.SaveFolder, bookName, outputFileName);
	}

	private IReadOnlyList<PlannedJob> Plan(IReadOnlyList<OutputPlan> outputs)
	{
		var inputs = outputs.SelectMany(InputPaths).ToHashSet(StringComparer.OrdinalIgnoreCase);
		var active = ActiveOutputPaths();

		return
		[
			.. outputs.Select(output => new PlannedJob(output.OutputPath, output.Source.Workbook,
				output.Source.Worksheet,
				active.Contains(output.OutputPath) ? ConflictKind.ConflictsWithActiveRequest
				: files.FileExists(output.OutputPath) ? ConflictKind.OverwritesExistingFile
				: ConflictKind.None,
				FindProblem(output, inputs)))
		];
	}

	/// <summary>The files a job reads: its workbook, its template and its fallback images.</summary>
	private static IEnumerable<string> InputPaths(OutputPlan job)
	{
		return
		[
			job.Source.Workbook.Path,
			job.Template.Presentation.Path,
			.. job.ImageInstructions.Select(image => image.FallbackImagePath).OfType<string>()
		];
	}

	/// <summary>The output paths of jobs that have not finished, in workflows that have not finished.</summary>
	private HashSet<string> ActiveOutputPaths()
	{
		return runtime.All
			.OfType<GenerationWorkflow>()
			.SelectMany(workflow => workflow.Slides)
			.Where(job => job.Status is JobStatus.Pending or JobStatus.Running or JobStatus.Paused or JobStatus.Failed)
			.Select(job => job.Output.OutputPath)
			.ToHashSet(StringComparer.OrdinalIgnoreCase);
	}

	private JobProblem FindProblem(OutputPlan job, HashSet<string> inputs)
	{
		if (new PresentationIdentifier(job.OutputPath).Type is PresentationType.Pptm or PresentationType.Potm)
			return JobProblem.UnsupportedOutputType;
		if (!files.FileExists(job.Source.Workbook.Path)) return JobProblem.WorkbookNotFound;
		if (!files.FileExists(job.Template.Presentation.Path)) return JobProblem.TemplateNotFound;
		if (inputs.Contains(job.OutputPath)) return JobProblem.OverwritesInput;
		if (job.Template.Slide.Index < 1) return JobProblem.InvalidTemplateSlide;

		return job.Source.RowFilter switch
		{
			IndexRangeFilter { Start: < 1 } => JobProblem.InvalidRowFilter,
			IndexRangeFilter filter when filter.End < filter.Start => JobProblem.InvalidRowFilter,
			PartitionBlockFilter { IsValid: false } => JobProblem.InvalidRowFilter,
			_ => JobProblem.None
		};
	}
}