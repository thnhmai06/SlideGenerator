/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Generation
 * File: SlideJob.cs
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
using SlideGenerator.Application.Generation.Logic;
using SlideGenerator.Application.Generation.Ports;
using SlideGenerator.Application.Workflows.Models;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Domain.Documents.Workbooks;
using SlideGenerator.Domain.Generation.Jobs;
using SlideGenerator.Domain.Generation.Recipes;
using SlideGenerator.Domain.Generation.Rows;
using SlideGenerator.Domain.Images;
using SlideGenerator.Domain.Workflows.Jobs;
using Math = System.Math;

namespace SlideGenerator.Application.Generation.Services;

/// <summary>
///     Produces one output presentation: one slide per selected row of one worksheet, written to a
///     <c>.partial</c> working file that replaces the final file only once every row succeeded.
/// </summary>
public sealed class SlideJob : LoggedJob<SlideJobState>
{
	// The working file is saved after at most this many generated rows …
	private const int SaveEveryRows = 10;

	private const int PrefetchRows = 3;

	// … or after at most this long, whichever comes first.
	private static readonly TimeSpan SaveEveryInterval = TimeSpan.FromSeconds(5);

	private readonly SlideServices _services;

	internal SlideJob(OutputPlan output, SlideServices services)
		: base("generation.slides",
			state => new JobProgress(state.Phase.ToString(), state.CurrentRow, state.TotalRows, output.OutputPath))
	{
		Output = output;
		_services = services;
	}

	/// <summary>What this job produces.</summary>
	public OutputPlan Output { get; }

	/// <summary>Publishes the live progress of this job's rows; created on first use, once the job has an index.</summary>
	private IRowReporter Rows => field ??= new RowReporter(Workflow.Id, Index, _services.Events);

	/// <inheritdoc />
	protected override ValueTask DiscardAsync(LoggedRun run)
	{
		JobOutput.DiscardPartial(_services.Files, Output.OutputPath, run.Logger);
		return default;
	}

	/// <inheritdoc />
	protected override async Task RunAsync(LoggedRun run, CancellationToken ct)
	{
		var logger = run.Logger;
		var files = _services.Files;
		var state = State;

		// The job works on its own .partial file and only moves it onto OutputPath once every row has been
		// generated, so a failed/cancelled run leaves the previous result in place. A fresh run clears a stale
		// working file.
		var partialPath = JobOutput.GetPartialPath(Output.OutputPath);
		if (!run.IsRecovery) PreflightCleanup.Run(files, partialPath, logger);

		// A job that stopped while committing resumes by finishing the move, never by adopting an old output file.
		if (state.Phase == GenerationPhase.Committing)
		{
			if (files.FileExists(partialPath)) files.MoveFile(partialPath, Output.OutputPath, true);
			else if (!files.FileExists(Output.OutputPath))
				throw new InvalidOperationException($"Working file '{partialPath}' is missing; the job cannot resume.");

			logger.LogInformation("Job complete: {OutputPath}", Output.OutputPath);
			var total = state.TotalRows ?? 0;
			await SaveAsync(new SlideJobState(GenerationPhase.Done, total, total), true).ConfigureAwait(false);
			return;
		}

		// The workbook is read once up front and released before any output/image work starts: every row the
		// pipeline needs is already in memory, so the source file is not held open for the whole job.
		List<int> dataRows;
		IReadOnlyList<IReadOnlyDictionary<ColumnIdentifier, string>> rows;
		using (var workbook = await _services.Workbooks.OpenWorkbookReadOnlyAsync(
			       Output.Source.Workbook, ct).ConfigureAwait(false))
		{
			var worksheet = workbook.GetWorksheet(Output.Source.Worksheet)
			                ?? throw new InvalidOperationException(
				                $"Sheet '{Output.Source.Worksheet.Name}' not found in '{Output.Source.Workbook.Path}'.");

			var headerToIndex = WorksheetRows.FilterColumns(WorksheetRows.BuildHeaderToIndexMap(worksheet),
				Output.Source.UsedColumns);
			var dataCount = Math.Max(0, worksheet.RowCount - 1);
			dataRows = (Output.Source.RowFilter?.GetIndices(dataCount) ?? Enumerable.Range(1, dataCount)).ToList();
			rows = WorksheetRows.ReadRows(worksheet, headerToIndex, dataRows);
		}

		if (state.Phase == GenerationPhase.Generating && state.TotalRows is { } expected && expected != dataRows.Count)
			throw new InvalidOperationException(
				$"The source has {dataRows.Count} rows but the job started with {expected}; stop the workflow and start it again.");

		// Phase A — create/open output (always the working file). At CreatingOutput a leftover working file may
		// be a template copy whose slides were not yet removed, so it is recreated; from Generating on it holds
		// the job's progress and is reopened.
		var templateId = Output.Template.Presentation;
		Presentation presentation;
		if (state.Phase != GenerationPhase.CreatingOutput && files.FileExists(partialPath))
			presentation = await OpenOutputAsync(new PresentationIdentifier(partialPath), logger, ct)
				.ConfigureAwait(false);
		else if (state.Phase == GenerationPhase.CreatingOutput)
			presentation = await CreateOutputAsync(partialPath, templateId, logger, ct).ConfigureAwait(false);
		else
			throw new InvalidOperationException($"Working file '{partialPath}' is missing; the job cannot resume.");

		var outputDisposed = false;
		try
		{
			var (templatePresentation, templateSlide) = await LoadTemplateSlideAsync(
					templateId, Output.Template.Slide.Index, logger, ct)
				.ConfigureAwait(false);
			// Kept alive for the rest of this method: Syncfusion's Slide.Clone() doesn't fully detach from
			// its source presentation (still resolves layout/master through it), so AddSlide()-ing a clone
			// of templateSlide throws NullReferenceException once the source that produced it has been disposed.
			using var templatePresentationHandle = templatePresentation;
			if (templateSlide is null)
				throw new InvalidOperationException(
					$"Template slide #{Output.Template.Slide.Index} not found in '{Output.Template.Presentation.Path}'.");
			var templateShapesByIdentifier = templateSlide.Shapes.ToDictionary(s => s.Identifier);

			// CurrentRow is the number of rows whose slide is already saved in the working file, so it is exactly
			// where the per-row pipeline continues.
			var startIndex = 0;
			if (state.Phase == GenerationPhase.CreatingOutput)
				await SaveAsync(new SlideJobState(GenerationPhase.Generating, 0, dataRows.Count), true)
					.ConfigureAwait(false);
			else if (state.Phase == GenerationPhase.Generating) startIndex = state.CurrentRow;

			startIndex = Math.Clamp(startIndex, 0, dataRows.Count);

			await GenerateAsync(run, rows, templateSlide, templateShapesByIdentifier, presentation, startIndex,
					dataRows,
					ct)
				.ConfigureAwait(false);

			// Commit: release the working file, then rename it onto the final output path (same directory, so
			// this is an atomic replace). Only now does the new result replace the previous one.
			presentation.Save();
			presentation.Dispose();
			outputDisposed = true;
			await SaveAsync(new SlideJobState(GenerationPhase.Committing, dataRows.Count, dataRows.Count), true)
				.ConfigureAwait(false);
			files.MoveFile(partialPath, Output.OutputPath, true);

			logger.LogInformation("Job complete: {OutputPath}", Output.OutputPath);
			await SaveAsync(new SlideJobState(GenerationPhase.Done, dataRows.Count, dataRows.Count), true)
				.ConfigureAwait(false);
		}
		finally
		{
			if (!outputDisposed) presentation.Dispose();
		}
	}

	#region Phase A — output

	private async Task<Presentation> OpenOutputAsync(PresentationIdentifier id, ILogger logger, CancellationToken ct)
	{
		logger.LogInformation("Opening output: {OutputPath}", id.Path);
		var presentation = await _services.Presentations.OpenPresentationAsync(id, ct).ConfigureAwait(false);
		if (presentation.IsWriteProtected) presentation.RemoveWriteProtection();
		return presentation;
	}

	private async Task<Presentation> CreateOutputAsync(
		string partialPath, PresentationIdentifier templateId, ILogger logger, CancellationToken ct)
	{
		logger.LogInformation("Creating output: {OutputPath}", partialPath);
		var dir = Path.GetDirectoryName(partialPath);
		if (dir != null) _services.Files.CreateDirectory(dir);
		_services.Files.CopyFile(templateId.Path, partialPath, true);

		var presentation = await OpenOutputAsync(new PresentationIdentifier(partialPath), logger, ct)
			.ConfigureAwait(false);
		for (var i = presentation.SlideCount - 1; i >= 0; i--) presentation.RemoveSlideAt(i);
		return presentation;
	}

	private async Task<(ReadOnlyPresentation Template, Slide? Slide)> LoadTemplateSlideAsync(
		PresentationIdentifier templateId, int slideIndex, ILogger logger, CancellationToken ct)
	{
		logger.LogInformation("Loading template slide: {Ppt} #{Index}", templateId.Path, slideIndex);
		var template = await _services.Presentations.OpenPresentationReadOnlyAsync(templateId, ct)
			.ConfigureAwait(false);
		var index = slideIndex - 1;
		var slide = index < 0 || index >= template.SlideCount ? null : template.Slides.ElementAt(index).Clone();
		return (template, slide);
	}

	#endregion

	#region Generating — one pipeline per row

	private async Task GenerateAsync(
		LoggedRun run, IReadOnlyList<IReadOnlyDictionary<ColumnIdentifier, string>> rows, Slide templateSlide,
		IReadOnlyDictionary<ShapeIdentifier, Shape> templateShapesByIdentifier, Presentation presentation,
		int startIndex, IReadOnlyList<int> dataRows, CancellationToken ct)
	{
		var images = ((GenerationWorkflow)Workflow).Images;
		var lastSavedIndex = startIndex;
		var sinceSave = Stopwatch.StartNew();
		for (var i = startIndex; i < dataRows.Count; i++)
		{
			// Pausing is cancelling: the job stops between rows and continues from its last saved state.
			ct.ThrowIfCancellationRequested();

			PrefetchAhead(rows, i, images);

			var row = dataRows[i] + 1;
			using var rowScope = run.Logger.BeginScope(new Dictionary<string, object>
				{ [WorkflowLog.RowIndex] = row });
			Rows.Report(row, RowStatus.Processing);

			// 1. Slide — one per row, in order. On a resume the working file may already hold it: the persisted
			// row only advances on a save, so the file can be ahead of it.
			if (presentation.SlideCount < i)
				throw new InvalidOperationException(
					$"Working file has {presentation.SlideCount} slides but row {i} needs slide {i}.");
			if (presentation.SlideCount == i) presentation.AddSlide(templateSlide.Clone());
			var slide = presentation.Slides.ElementAt(i);

			// 2. Text.
			var rowValues = rows[i];
			var textValues = BuildRowTextValues(rowValues, Output.TextInstructions);
			foreach (var shape in slide.Shapes) _services.Text.Compose(shape, textValues);

			// 3. Images.
			var shapesByIdentifier = slide.Shapes.ToDictionary(s => s.Identifier);
			foreach (var instruction in Output.ImageInstructions)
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

					await using var imageData = await ResolveShapeImageAsync(source, instruction, targetSize, images,
						row, run, ct).ConfigureAwait(false);
					if (imageData != null) targetShape.SetImage(imageData);
				}
			}

			// Live progress only: the saved row must never run ahead of the working file.
			Rows.Report(row, RowStatus.Done);
			Show(new SlideJobState(GenerationPhase.Generating, i + 1, dataRows.Count));

			var isLast = i == dataRows.Count - 1;
			if (isLast || i + 1 - lastSavedIndex >= SaveEveryRows || sinceSave.Elapsed >= SaveEveryInterval)
			{
				Rows.Report(row, RowStatus.Processing, RowStage.SavingOutput);
				presentation.Save();
				lastSavedIndex = i + 1;
				sinceSave.Restart();
				await SaveAsync(new SlideJobState(GenerationPhase.Generating, lastSavedIndex, dataRows.Count))
					.ConfigureAwait(false);
			}
		}
	}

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
		string source, ImageInstruction instruction, Size targetSize, ImageCache images, int row, LoggedRun run,
		CancellationToken ct)
	{
		var files = _services.Files;
		switch (ImageSourcePolicy.Classify(files, source, Output.AllowLocalPaths, out var url))
		{
			case ImageSourceKind.LocalFile:
				return await EditImageFromPathAsync(source, targetSize, instruction.Edit, run.Logger)
					.ConfigureAwait(false);

			case ImageSourceKind.Url:
			{
				var path = await images.GetImagePathAsync(url!, u => Rows.Report(row, RowStatus.Processing,
					RowStage.Downloading, u.ToString()), ct).ConfigureAwait(false);
				if (path != null)
				{
					var edited = await EditImageFromPathAsync(path, targetSize, instruction.Edit, run.Logger)
						.ConfigureAwait(false);
					if (edited != null) return edited;
				}

				break;
			}
		}

		if (instruction.FallbackImagePath is { } fallback && files.FileExists(fallback))
			return await EditImageFromPathAsync(fallback, targetSize, instruction.Edit, run.Logger)
				.ConfigureAwait(false);

		return null;
	}

	private void PrefetchAhead(
		IReadOnlyList<IReadOnlyDictionary<ColumnIdentifier, string>> rows, int currentIndex, ImageCache images)
	{
		if (Output.ImageInstructions.Count == 0) return;

		var last = Math.Min(currentIndex + PrefetchRows, rows.Count - 1);
		for (var r = currentIndex + 1; r <= last; r++)
		{
			var rowValues = rows[r];
			foreach (var instruction in Output.ImageInstructions)
				if (ImageSourcePolicy.Classify(
					    _services.Files,
					    RowValues.GetSource(rowValues, instruction.Columns),
					    Output.AllowLocalPaths,
					    out var url) == ImageSourceKind.Url)
					images.Prefetch(url!);
		}
	}

	private async Task<MemoryStream?> EditImageFromPathAsync(
		string path, Size targetSize, ImageEditInstruction editInstruction, ILogger logger)
	{
		using var image = _services.ImageLoader.Open(path);
		return await CropToPngAsync(image, targetSize, editInstruction, path, logger).ConfigureAwait(false);
	}

	private async Task<MemoryStream?> CropToPngAsync(
		Image image, Size targetSize, ImageEditInstruction editInstruction, string sourceLabel, ILogger logger)
	{
		try
		{
			using var cropped = await _services.Cropper.CropAsync(image, targetSize, [.. editInstruction.RoiOptions])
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
			logger.LogWarning(ex, "Image edit failed: {Source}", sourceLabel);
			return null;
		}
	}

	#endregion
}