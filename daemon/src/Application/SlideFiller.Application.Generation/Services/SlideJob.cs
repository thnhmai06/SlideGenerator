/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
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
using SlideFiller.Application.Documents.Logic;
using SlideFiller.Application.Generation.Logic;
using SlideFiller.Application.Generation.Ports;
using SlideFiller.Application.Workflows.Models;
using SlideFiller.Application.Workflows.Services;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Domain.Generation.Rows;
using SlideFiller.Domain.Images;
using SlideFiller.Domain.Workflows.Jobs;
using Math = System.Math;

namespace SlideFiller.Application.Generation.Services;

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

		// Held until the result replaces this file, so a program that has it open is noticed before any work is done
		// and none can open it meanwhile.
		using var outputLock = files.FileExists(Output.OutputPath) ? files.LockFile(Output.OutputPath) : null;
		if (!run.IsRecovery) PreflightCleanup.Run(files, partialPath, logger);

		// A job that stopped while committing resumes by finishing the move, never by adopting an old output file.
		if (state.Phase == GenerationPhase.Committing)
		{
			if (files.FileExists(partialPath))
				await CommitAsync(state.TotalRows ?? 0, outputLock, logger).ConfigureAwait(false);
			else if (files.FileExists(Output.OutputPath))
				await FinishAsync(state.TotalRows ?? 0, logger).ConfigureAwait(false);
			else
				throw new InvalidOperationException($"Working file '{partialPath}' is missing; the job cannot resume.");
			return;
		}

		// The workbook is read once up front and released before any output/image work starts: every row the
		// pipeline needs is already in memory, so the source file is not held open for the whole job.
		List<int> dataRows;
		IReadOnlyList<IReadOnlyDictionary<ColumnIdentifier, string>> rows;
		using (var workbook = await _services.Workbooks.OpenWorkbookAsync(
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
				$"The source has {dataRows.Count} rows but the job started with {expected}; stop this job and start the recipe again.");

		logger.LogInformation("Read {Count} rows of '{Sheet}'", dataRows.Count, Output.Source.Worksheet.Name);
		if (dataRows.Count == 0)
		{
			logger.LogWarning("No row of '{Sheet}' is selected, so no file is written", Output.Source.Worksheet.Name);
			await SaveAsync(new SlideJobState(GenerationPhase.Done, 0, 0), true).ConfigureAwait(false);
			return;
		}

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
			// Kept open for the rest of this method: every row copies the slide out of it.
			using var templatePresentationHandle = templatePresentation;
			if (templateSlide is null)
				throw new InvalidOperationException(
					$"Template slide #{Output.Template.Slide.Index} not found in '{Output.Template.Presentation.Path}'.");

			// CurrentRow is the number of rows whose slide is already saved in the working file, so it is exactly
			// where the per-row pipeline continues.
			var startIndex = 0;
			if (state.Phase == GenerationPhase.CreatingOutput)
			{
				if (templateSlide.Uncopyable is { Count: > 0 } uncopyable)
					logger.LogWarning("The template slide has {Parts}, which the generated slides will not have",
						string.Join(", ", uncopyable));
				await SaveAsync(new SlideJobState(GenerationPhase.Generating, 0, dataRows.Count), true)
					.ConfigureAwait(false);
			}
			else if (state.Phase == GenerationPhase.Generating) startIndex = state.CurrentRow;

			startIndex = Math.Clamp(startIndex, 0, dataRows.Count);

			await GenerateAsync(run, rows, templateSlide, presentation, startIndex, dataRows, ct)
				.ConfigureAwait(false);

			// Commit: release the working file, then rename it onto the final output path (same directory, so
			// this is an atomic replace). Only now does the new result replace the previous one.
			JobOutput.SavePartial(files, presentation, Output.OutputPath);
			presentation.Dispose();
			outputDisposed = true;
			await SaveAsync(new SlideJobState(GenerationPhase.Committing, dataRows.Count, dataRows.Count), true)
				.ConfigureAwait(false);
			await CommitAsync(dataRows.Count, outputLock, logger).ConfigureAwait(false);
		}
		finally
		{
			if (!outputDisposed) presentation.Dispose();
		}
	}

	#region Commit

	private async Task CommitAsync(int total, IDisposable? outputLock, ILogger logger)
	{
		// Windows does not replace a file that is open, so the lock is given up for the move. When another program
		// gets in between, the move fails and resuming the job only has to do it again.
		outputLock?.Dispose();
		_services.Files.MoveFile(JobOutput.GetPartialPath(Output.OutputPath), Output.OutputPath, true);
		await FinishAsync(total, logger).ConfigureAwait(false);
	}

	private async Task FinishAsync(int total, ILogger logger)
	{
		logger.LogInformation("Job complete: {OutputPath}", Output.OutputPath);
		await SaveAsync(new SlideJobState(GenerationPhase.Done, total, total), true).ConfigureAwait(false);
	}

	#endregion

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

	private async Task<(ReadOnlyPresentation Template, ReadOnlySlide? Slide)> LoadTemplateSlideAsync(
		PresentationIdentifier templateId, int slideIndex, ILogger logger, CancellationToken ct)
	{
		logger.LogInformation("Loading template slide: {Ppt} #{Index}", templateId.Path, slideIndex);
		var template = await _services.Presentations.OpenPresentationReadOnlyAsync(templateId, ct)
			.ConfigureAwait(false);
		var index = slideIndex - 1;
		var slide = index < 0 || index >= template.SlideCount ? null : template.Slides.ElementAt(index);
		return (template, slide);
	}

	#endregion

	#region Generating — one pipeline per row

	private async Task GenerateAsync(
		LoggedRun run, IReadOnlyList<IReadOnlyDictionary<ColumnIdentifier, string>> rows, ReadOnlySlide templateSlide,
		Presentation presentation, int startIndex, IReadOnlyList<int> dataRows, CancellationToken ct)
	{
		var images = ((GenerationWorkflow)Workflow).Images;
		var lastSavedIndex = startIndex;
		var sinceSave = Stopwatch.StartNew();
		var done = startIndex;
		try
		{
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
				if (presentation.SlideCount == i) presentation.AddSlide(templateSlide);
				var slide = presentation.Slides.ElementAt(i);

				// 2. Text.
				var rowValues = rows[i];
				var textValues = BuildRowTextValues(rowValues, Output.TextInstructions);
				foreach (var shape in slide.Shapes) _services.Text.Compose(shape, textValues);
				if (slide.Notes is { } notes) _services.Text.Compose(notes, textValues);

				// 3. Images. Several shapes may carry the same name: each gets the image, cropped to its own frame.
				var problems = new HashSet<string>();
				foreach (var instruction in Output.ImageInstructions)
				{
					var source = RowValues.GetSource(rowValues, instruction.Columns);
					foreach (var shape in slide.Shapes.Where(s => instruction.Shapes.Contains(s.Identifier)))
					{
						var targetSize = new Size(
							Math.Max(1, (int)Math.Round(shape.Bounds.Width, MidpointRounding.AwayFromZero)),
							Math.Max(1, (int)Math.Round(shape.Bounds.Height, MidpointRounding.AwayFromZero)));

						var (image, problem) = await ResolveShapeImageAsync(source, instruction, targetSize, images,
							row, run.Logger, ct).ConfigureAwait(false);
						await using var _ = image;
						if (image != null) shape.SetImage(image);
						else if (problem != null) problems.Add(problem);
					}
				}

				// Live progress only: the saved row must never run ahead of the working file.
				Show(new SlideJobState(GenerationPhase.Generating, i + 1, dataRows.Count));

				var isLast = i == dataRows.Count - 1;
				if (isLast || i + 1 - lastSavedIndex >= SaveEveryRows || sinceSave.Elapsed >= SaveEveryInterval)
				{
					Rows.Report(row, RowStatus.Processing, RowStage.SavingOutput);
					JobOutput.SavePartial(_services.Files, presentation, Output.OutputPath);
					lastSavedIndex = i + 1;
					sinceSave.Restart();
					await SaveAsync(new SlideJobState(GenerationPhase.Generating, lastSavedIndex, dataRows.Count))
						.ConfigureAwait(false);
				}

				done = i + 1;
				run.Logger.LogInformation("Row {Row} done", row);
				Rows.Report(row, RowStatus.Done, note: problems.Count == 0 ? null : string.Join("; ", problems));
			}
		}
		catch (OperationCanceledException) when (ct.IsCancellationRequested && done > lastSavedIndex)
		{
			// Paused: keep every finished row. The slide of the interrupted one may be half filled, so it goes.
			try
			{
				while (presentation.SlideCount > done) presentation.RemoveSlideAt(presentation.SlideCount - 1);
				JobOutput.SavePartial(_services.Files, presentation, Output.OutputPath);
				await SaveAsync(new SlideJobState(GenerationPhase.Generating, done, dataRows.Count))
					.ConfigureAwait(false);
			}
			catch (Exception ex)
			{
				run.Logger.LogWarning(ex, "Could not save on pause; the rows since the last save will be redone");
			}

			throw;
		}
	}

	internal static IReadOnlyDictionary<string, string> BuildRowTextValues(
		IReadOnlyDictionary<ColumnIdentifier, string> rowValues, IReadOnlyList<TextInstruction> instructions)
	{
		var result = new Dictionary<string, string>();
		foreach (var instruction in instructions)
		{
			var value = RowValues.GetSource(rowValues, instruction.Columns);
			foreach (var placeholder in instruction.Placeholders) result[placeholder] = value;
		}

		return result;
	}

	#endregion

	#region Image helpers

	/// <summary>
	///     Returns the image a shape gets, from the cell or else from the fallback. Without one, returns why, or
	///     nothing when the row simply names no image.
	/// </summary>
	private async Task<(MemoryStream? Image, string? Problem)> ResolveShapeImageAsync(
		string source, ImageInstruction instruction, Size targetSize, ImageCache images, int row, ILogger logger,
		CancellationToken ct)
	{
		string? path = null;
		string? problem = null;
		switch (ImageSourcePolicy.Classify(_services.Files, source, Output.AllowLocalPaths, out var url))
		{
			case ImageSourceKind.LocalFile:
				path = source;
				break;

			case ImageSourceKind.Url:
				(path, problem) = await images.FetchAsync(url!, u => Rows.Report(row, RowStatus.Processing,
					RowStage.Downloading, u.ToString()), ct).ConfigureAwait(false);
				break;

			default:
				if (source.Length > 0) problem = "not an image link or an allowed file";
				break;
		}

		if (path != null)
		{
			(var image, problem) = await EditImageAsync(path, targetSize, instruction.Edit).ConfigureAwait(false);
			if (image != null) return (image, null);
		}

		if (problem != null)
		{
			problem = $"{SingleLine(source)}: {SingleLine(problem)}";
			logger.LogWarning("No image from {Problem}", problem);
		}

		if (instruction.FallbackImagePath is not { } fallback) return (null, problem);

		var (fallbackImage, fallbackProblem) = _services.Files.FileExists(fallback)
			? await EditImageAsync(fallback, targetSize, instruction.Edit).ConfigureAwait(false)
			: (null, "the file does not exist");
		if (fallbackImage != null) return (fallbackImage, null);

		fallbackProblem = $"{SingleLine(fallback)}: {SingleLine(fallbackProblem!)}";
		logger.LogWarning("No image from the fallback {Problem}", fallbackProblem);
		return (null, problem is null ? fallbackProblem : $"{problem}; {fallbackProblem}");
	}

	/// <summary>Strips line endings, so a cell or a message cannot forge lines in the log.</summary>
	private static string SingleLine(string value)
	{
		return value.ReplaceLineEndings(" ");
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

	/// <summary>Opens an image file and crops it to a frame. Returns why when the file gives no image.</summary>
	private async Task<(MemoryStream? Image, string? Problem)> EditImageAsync(
		string path, Size targetSize, ImageEditInstruction edit)
	{
		try
		{
			using var image = _services.ImageLoader.Open(path);
			using var cropped = await _services.Cropper.CropAsync(image, targetSize, [.. edit.RoiOptions])
				.ConfigureAwait(false);
			if (cropped == null) return (null, "no area of the image fits the crop options");
			var png = new MemoryStream();
			cropped.ToPng(png);
			png.Position = 0;
			return (png, null);
		}
		catch (Exception ex) when (ex is not OperationCanceledException)
		{
			return (null, ex.Message);
		}
	}

	#endregion
}