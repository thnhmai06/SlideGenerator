/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Recipes
 * File: JobExecutor.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Diagnostics;
using System.Drawing;
using Microsoft.Extensions.Logging;
using SlideGenerator.Application.Documents.Logic;
using SlideGenerator.Application.Documents.Ports;
using SlideGenerator.Application.Images.Ports;
using SlideGenerator.Application.Images.Services;
using SlideGenerator.Application.Recipes.Logic;
using SlideGenerator.Application.Recipes.Models;
using SlideGenerator.Application.Recipes.Ports;
using SlideGenerator.Application.Storage.Ports;
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Domain.Documents.Workbooks;
using SlideGenerator.Domain.Images;
using SlideGenerator.Domain.Recipes;
using SlideGenerator.Domain.Workflows;
using SlideGenerator.Domain.Workflows.Jobs;
using Math = System.Math;

namespace SlideGenerator.Application.Recipes.Services;

/// <summary>
///     The slide-generation job (create/open output → one pipeline per row) for one worksheet/presentation pair.
///     Knows nothing about concurrency, pause/resume beyond what
///     <see cref="IJobContext" /> hands it, or persistence beyond <see cref="IJobContext.ReportAsync" /> — the
///     owning <c>JobsWorkflow</c> handles those. Ported from the former <c>JobRunner.Phases.cs</c>.
/// </summary>
internal sealed class JobExecutor(
	IPlanCodec codec,
	IWorkbookService workbookService,
	IPresentationService presentationService,
	IFileStore files,
	TextComposer textComposer,
	ICropper cropper,
	IImageLoader imageLoader,
	IRowEvents rowEvents,
	ILogger<JobExecutor> logger)
{
	// The working file is saved after at most this many generated rows …
	private const int SaveEveryRows = 10;

	/// <summary>How many upcoming rows' image URLs to prefetch in the background.</summary>
	private const int PrefetchRows = 3;

	// … or after at most this long, whichever comes first.
	private static readonly TimeSpan SaveEveryInterval = TimeSpan.FromSeconds(5);

	/// <summary>Runs the job to completion, or until <paramref name="ct" /> is cancelled.</summary>
	public async Task<JobSnapshot> RunAsync(
		JobSnapshot initial, IJobContext context, ImageCache images, CancellationToken ct)
	{
		var jobLogger = context.Logger ?? logger;
		var workflowId = initial.WorkflowId;
		var jobId = initial.JobId;
		var spec = codec.Read(initial.Payload);
		// A job that has not started yet persists an empty phase.
		var phase = string.IsNullOrEmpty(initial.Phase) ? GenerationPhase.CreatingOutput : initial.Phase;

		// The job works on its own .partial file and only moves it onto OutputPath once every row has been
		// generated, so a failed/cancelled run leaves the previous result in place. A fresh run clears a stale
		// working file.
		var partialPath = JobOutput.GetPartialPath(spec.OutputPath);
		if (!context.IsResume) PreflightCleanup.Run(files, partialPath, jobLogger);

		// The workbook is read once up front and released before any output/image work starts: every row the
		// pipeline needs is already in memory, so the source file is not held open for the whole job.
		List<int> dataRows;
		IReadOnlyList<IReadOnlyDictionary<ColumnIdentifier, string>> rows;
		using (var workbook = await workbookService.OpenWorkbookReadOnlyAsync(
			       spec.Source.Workbook, ct).ConfigureAwait(false))
		{
			var worksheet = workbook.GetWorksheet(spec.Source.Worksheet.Name)
			                ?? throw new InvalidOperationException(
				                $"Sheet '{spec.Source.Worksheet.Name}' not found in '{spec.Source.Workbook.Path}'.");

			var headerToIndex = WorksheetRows.FilterColumns(WorksheetRows.BuildHeaderToIndexMap(worksheet),
				spec.Source.UsedColumns);
			var dataCount = Math.Max(0, worksheet.RowCount - 1);
			dataRows = (spec.Source.RowFilter?.GetIndices(dataCount) ?? Enumerable.Range(1, dataCount)).ToList();
			rows = WorksheetRows.ReadRows(worksheet, headerToIndex, dataRows);
		}

		// Phase A — create/open output (always the working file).
		var templateId = spec.Template.Presentation;
		Presentation output;
		// At CreatingOutput a leftover working file may be a template copy whose slides were not yet removed, so
		// it is recreated; from Generating on (or a legacy phase) it holds the job's progress and is reopened.
		if (phase != GenerationPhase.CreatingOutput && files.FileExists(partialPath))
		{
			output = await OpenOutputAsync(new PresentationIdentifier(partialPath), jobLogger, ct)
				.ConfigureAwait(false);
		}
		else if (phase == GenerationPhase.CreatingOutput)
		{
			output = await CreateOutputAsync(partialPath, templateId, jobLogger, ct).ConfigureAwait(false);
		}
		else if (files.FileExists(spec.OutputPath))
		{
			// A resumed job past CreatingOutput whose working file is gone, but the final file is there: the
			// previous attempt had already committed it and crashed before persisting Complete.
			jobLogger.LogInformation("Output already committed: {OutputPath}", spec.OutputPath);
			return initial with
			{
				JobStatus = JobStatus.Complete, Phase = GenerationPhase.Done, CurrentIndex = dataRows.Count,
				Timestamp = DateTimeOffset.UtcNow, TotalRows = dataRows.Count
			};
		}
		else
		{
			throw new InvalidOperationException(
				$"Working file '{partialPath}' is missing; job {jobId} cannot resume.");
		}

		var outputDisposed = false;
		try
		{
			var (templatePresentation, templateSlide) = await LoadTemplateSlideAsync(
					templateId, spec.Template.Slide.Index, jobLogger, ct)
				.ConfigureAwait(false);
			// Kept alive for the rest of this method: Syncfusion's Slide.Clone() doesn't fully detach from
			// its source presentation (still resolves layout/master through it), so AddSlide()-ing a clone
			// of templateSlide (see RunGeneratingAsync) throws NullReferenceException once the source
			// that produced it has been disposed.
			using var templatePresentationHandle = templatePresentation;
			if (templateSlide is null)
				throw new InvalidOperationException(
					$"Template slide #{spec.Template.Slide.Index} not found in '{spec.Template.Presentation.Path}'.");
			var templateShapesByIdentifier = templateSlide.Shapes.ToDictionary(s => s.Identifier);

			// CurrentIndex is the number of rows whose slide is already saved in the working file, so it is
			// exactly where the per-row pipeline continues. A legacy phase (CreatingSlides/FillingText/
			// FillingImages) starts over at row 0: the work is idempotent (existing slides are reused and
			// refilled).
			var startIndex = 0;
			if (phase == GenerationPhase.CreatingOutput)
				await AdvancePhaseAsync(context, initial, GenerationPhase.Generating, 0, dataRows.Count, ct)
					.ConfigureAwait(false);
			else if (phase == GenerationPhase.Generating) startIndex = initial.CurrentIndex;

			startIndex = Math.Clamp(startIndex, 0, dataRows.Count);

			await RunGeneratingAsync(initial, images, workflowId, jobId, spec, rows, templateSlide,
					templateShapesByIdentifier,
					output, startIndex, dataRows, context, jobLogger, ct)
				.ConfigureAwait(false);

			// Commit: release the working file, then rename it onto the final output path (same directory, so
			// this is an atomic replace). Only now does the new result replace the previous one.
			output.Save();
			output.Dispose();
			outputDisposed = true;
			files.MoveFile(partialPath, spec.OutputPath, true);

			jobLogger.LogInformation("Job complete: {OutputPath}", spec.OutputPath);
			return initial with
			{
				JobStatus = JobStatus.Complete, Phase = GenerationPhase.Done, CurrentIndex = dataRows.Count,
				Timestamp = DateTimeOffset.UtcNow, TotalRows = dataRows.Count
			};
		}
		finally
		{
			if (!outputDisposed) output.Dispose();
		}
	}

	private static async Task AdvancePhaseAsync(
		IJobContext context, JobSnapshot job, string phase,
		int currentIndex, int totalRows, CancellationToken ct)
	{
		var record = job with
		{
			JobStatus = JobStatus.Running, Phase = phase, CurrentIndex = currentIndex,
			Timestamp = DateTimeOffset.UtcNow, TotalRows = totalRows
		};
		await context.ReportAsync(record, true, ct).ConfigureAwait(false);
	}

	#region Shared row helpers

	private void ReportRow(string workflowId, int jobId, int rowIndex, RowStatus status,
		RowStage stage = RowStage.None, string? note = null)
	{
		rowEvents.Publish(new RowProgress
		{
			WorkflowId = workflowId,
			JobId = jobId,
			RowIndex = rowIndex,
			Status = status,
			Stage = stage,
			Note = note,
			Timestamp = DateTimeOffset.UtcNow
		});
	}

	#endregion

	#region Phase A — output

	private async Task<Presentation> OpenOutputAsync(PresentationIdentifier id, ILogger jobLogger,
		CancellationToken ct)
	{
		jobLogger.LogInformation("Opening output: {OutputPath}", id.Path);
		var presentation = await presentationService.OpenPresentationAsync(id, ct).ConfigureAwait(false);
		if (presentation.IsWriteProtected) presentation.RemoveWriteProtection();
		return presentation;
	}

	private async Task<Presentation> CreateOutputAsync(
		string partialPath, PresentationIdentifier templateId, ILogger jobLogger, CancellationToken ct)
	{
		jobLogger.LogInformation("Creating output: {OutputPath}", partialPath);
		var dir = Path.GetDirectoryName(partialPath);
		if (dir != null) files.CreateDirectory(dir);
		files.CopyFile(templateId.Path, partialPath, true);

		var presentation = await OpenOutputAsync(new PresentationIdentifier(partialPath), jobLogger, ct)
			.ConfigureAwait(false);
		for (var i = presentation.SlideCount - 1; i >= 0; i--) presentation.RemoveSlideAt(i);
		return presentation;
	}

	/// <summary>
	///     Opens the template presentation and clones the requested slide out of it. Returns the opened
	///     presentation alongside the clone — callers must keep it alive (not dispose of it) for as long as the
	///     clone (or a further clone of it) may still be added to another presentation; see the caller in
	///     <see cref="RunAsync" /> for why.
	/// </summary>
	private async Task<(ReadOnlyPresentation Template, Slide? Slide)> LoadTemplateSlideAsync(
		PresentationIdentifier templateId, int slideIndex, ILogger jobLogger, CancellationToken ct)
	{
		jobLogger.LogInformation("Loading template slide: {Ppt} #{Index}", templateId.Path, slideIndex);
		var template = await presentationService.OpenPresentationReadOnlyAsync(templateId, ct)
			.ConfigureAwait(false);
		var index = slideIndex - 1;
		var slide = index < 0 || index >= template.SlideCount ? null : template.Slides.ElementAt(index).Clone();
		return (template, slide);
	}

	#endregion

	#region Generating — one pipeline per row

	private async Task RunGeneratingAsync(
		JobSnapshot job, ImageCache images, string workflowId, int jobId, OutputPlan spec,
		IReadOnlyList<IReadOnlyDictionary<ColumnIdentifier, string>> rows, Slide templateSlide,
		IReadOnlyDictionary<ShapeIdentifier, Shape> templateShapesByIdentifier, Presentation output,
		int startIndex, IReadOnlyList<int> dataRows,
		IJobContext context, ILogger jobLogger, CancellationToken ct)
	{
		var lastSavedIndex = startIndex;
		var sinceSave = Stopwatch.StartNew();
		for (var i = startIndex; i < dataRows.Count; i++)
		{
			ct.ThrowIfCancellationRequested();
			await context.CheckpointAsync(ct).ConfigureAwait(false);

			PrefetchAhead(rows, i, spec, images);

			var dataRow = dataRows[i];
			using var rowScope = (context.Logger ?? logger).BeginScope(new Dictionary<string, object>
				{ ["RowIndex"] = dataRow + 1 });
			ReportRow(workflowId, jobId, dataRow + 1, RowStatus.Processing);

			// 1. Slide — one per row, in order. On a resume the working file may already hold it: the persisted
			// index only advances on a save, so the file can be ahead of it.
			if (output.SlideCount < i)
				throw new InvalidOperationException(
					$"Working file has {output.SlideCount} slides but row {i} needs slide {i}.");
			if (output.SlideCount == i) output.AddSlide(templateSlide.Clone());
			var slide = output.Slides.ElementAt(i);

			// 2. Text.
			var rowValues = rows[i];
			var textValues = BuildRowTextValues(rowValues, spec.TextInstructions);
			foreach (var shape in slide.Shapes) textComposer.Compose(shape, textValues);

			// 3. Images.
			var shapesByIdentifier = slide.Shapes.ToDictionary(s => s.Identifier);
			foreach (var instruction in spec.ImageInstructions)
			{
				var source = RowValues.GetSource(rowValues, instruction.Columns);
				foreach (var shapeIdentifier in instruction.Shapes)
				{
					if (!templateShapesByIdentifier.TryGetValue(shapeIdentifier, out var templateShape)) continue;
					if (!shapesByIdentifier.TryGetValue(shapeIdentifier, out var targetShape)) continue;

					var targetSize = new Size(
						Math.Max(1,
							(int)Math.Round(templateShape.Bounds.Width, MidpointRounding.AwayFromZero)),
						Math.Max(1,
							(int)Math.Round(templateShape.Bounds.Height, MidpointRounding.AwayFromZero)));

					await using var imageData = await ResolveShapeImageAsync(source, spec.AllowLocalPaths, instruction,
						targetSize,
						images, dataRow + 1, workflowId, jobId, jobLogger, ct).ConfigureAwait(false);
					if (imageData != null) targetShape.SetImage(imageData);
				}
			}

			// Live progress only: the persisted index must never run ahead of the working file.
			ReportRow(workflowId, jobId, dataRow + 1, RowStatus.Done);
			context.Publish(job with
			{
				JobStatus = JobStatus.Running, Phase = GenerationPhase.Generating, CurrentIndex = i + 1,
				Timestamp = DateTimeOffset.UtcNow, TotalRows = dataRows.Count
			});

			var isLast = i == dataRows.Count - 1;
			if (isLast || i + 1 - lastSavedIndex >= SaveEveryRows || sinceSave.Elapsed >= SaveEveryInterval)
			{
				ReportRow(workflowId, jobId, dataRow + 1, RowStatus.Processing, RowStage.SavingOutput);
				output.Save();
				lastSavedIndex = i + 1;
				sinceSave.Restart();
				await context.ReportAsync(
					job with
					{
						JobStatus = JobStatus.Running, Phase = GenerationPhase.Generating,
						CurrentIndex = lastSavedIndex, Timestamp = DateTimeOffset.UtcNow, TotalRows = dataRows.Count
					},
					false, ct).ConfigureAwait(false);
			}
		}
	}

	/// <summary>
	///     Reads a data row and builds a placeholder → value map. For each <see cref="TextInstruction" />
	///     the first non-empty cell across its column list wins; all its placeholders map to that value.
	/// </summary>
	internal static IReadOnlyDictionary<string, string> BuildRowTextValues(
		IReadOnlyDictionary<ColumnIdentifier, string> rowValues, IReadOnlyList<TextInstruction> instructions)
	{
		var result = new Dictionary<string, string>();
		foreach (var instruction in instructions)
		{
			var value = instruction.Columns
				.Select(rowValues.GetValueOrDefault)
				.FirstOrDefault(v => !string.IsNullOrEmpty(v)) ?? "";
			foreach (var placeholder in instruction.Placeholders) result[placeholder] = value;
		}

		return result;
	}

	#endregion

	#region Image helpers

	private async Task<MemoryStream?> ResolveShapeImageAsync(
		string source, bool allowLocalPaths, ImageInstruction instruction, Size targetSize, ImageCache images,
		int rowIndex, string workflowId, int jobId, ILogger jobLogger, CancellationToken ct)
	{
		switch (ImageSourcePolicy.Classify(files, source, allowLocalPaths, out var url))
		{
			case ImageSourceKind.LocalFile:
				return await EditImageFromPathAsync(source, targetSize, instruction.Edit, jobLogger)
					.ConfigureAwait(false);

			case ImageSourceKind.Url:
			{
				var path = await images.GetImagePathAsync(url!, u => ReportRow(workflowId, jobId, rowIndex,
					RowStatus.Processing, RowStage.Downloading, u.ToString()), ct).ConfigureAwait(false);
				if (path != null)
				{
					var edited = await EditImageFromPathAsync(path, targetSize, instruction.Edit,
						jobLogger).ConfigureAwait(false);
					if (edited != null) return edited;
				}

				break;
			}
		}

		if (instruction.FallbackImagePath is { } fallback && files.FileExists(fallback))
			return await EditImageFromPathAsync(fallback, targetSize, instruction.Edit, jobLogger)
				.ConfigureAwait(false);

		return null;
	}

	/// <summary>
	///     Kicks off background prefetch for up to <see cref="PrefetchRows" /> upcoming rows' URLs. The cache
	///     swallows every failure — this never throws.
	/// </summary>
	private void PrefetchAhead(
		IReadOnlyList<IReadOnlyDictionary<ColumnIdentifier, string>> rows, int currentIndex,
		OutputPlan spec, ImageCache images)
	{
		if (spec.ImageInstructions.Count == 0) return;

		var last = Math.Min(currentIndex + PrefetchRows, rows.Count - 1);
		for (var r = currentIndex + 1; r <= last; r++)
		{
			var rowValues = rows[r];
			foreach (var instruction in spec.ImageInstructions)
				if (ImageSourcePolicy.Classify(
					    files,
					    RowValues.GetSource(rowValues, instruction.Columns),
					    spec.AllowLocalPaths,
					    out var url) == ImageSourceKind.Url)
					images.Prefetch(url!);
		}
	}

	private async Task<MemoryStream?> EditImageFromPathAsync(
		string path, Size targetSize, ImageEditInstruction editInstruction, ILogger jobLogger)
	{
		using var image = imageLoader.Open(path);
		return await CropToPngAsync(image, targetSize, editInstruction, path, jobLogger).ConfigureAwait(false);
	}

	private async Task<MemoryStream?> CropToPngAsync(
		Image image, Size targetSize, ImageEditInstruction editInstruction, string sourceLabel, ILogger jobLogger)
	{
		try
		{
			using var cropped = await cropper.CropAsync(image, targetSize, [.. editInstruction.RoiOptions])
				.ConfigureAwait(false);
			if (cropped == null) return null;
			var png = new MemoryStream();
			cropped.ToPng(png);
			png.Position = 0;
			return png;
		}
		catch (OperationCanceledException)
		{
			throw;
		}
		catch (Exception ex)
		{
			jobLogger.LogWarning(ex, "Image edit failed: {Source}", sourceLabel);
			return null;
		}
	}

	#endregion
}