/*
 * Copyright (C) 2027 Mai Thành (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: WorksheetJob.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideFiller.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;
using Microsoft.Extensions.Logging;
using SlideFiller.Application.Documents.Logic;
using SlideFiller.Application.Documents.Ports;
using SlideFiller.Application.Generation.Logic;
using SlideFiller.Application.Generation.Messages;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Shared;
using Records = System.Collections.Generic.IReadOnlyList<System.Collections.Generic.IReadOnlyDictionary<
	SlideFiller.Domain.Documents.Workbooks.ColumnIdentifier, string>>;

namespace SlideFiller.Application.Generation.Services;

/// <summary>
///     Turns the rows of one worksheet into the slides of one presentation. Each run compares what was saved with
///     what exists and does what is missing.
/// </summary>
public sealed class WorksheetJob : Workflows.Services.Job<WorksheetState>
{
	private const int PrefetchRows = 3;

	private readonly WorksheetFiles _files;
	private readonly WorksheetServices _services;

	// What is being written, for a disk that gets full.
	private string _writing;

	internal WorksheetJob(PresentationPlan output, string folder, WorksheetServices services)
		: base($"{output.WorkbookName}/{output.Name}", "generation.slides",
			state => new JobProgress(state.Saved, state.Total ?? output.Rows))
	{
		Plan = output;
		_services = services;
		_files = new WorksheetFiles(output.PresentationPath, folder);
		_writing = folder;
	}

	/// <summary>The output this worksheet produces.</summary>
	public PresentationPlan Plan { get; }

	/// <summary>Gets whether a save was cut off and could not be undone yet, so the working folder has to stay.</summary>
	internal bool IsCutOff { get; private set; }

	/// <inheritdoc />
	public override Task RecoverAsync()
	{
		IsCutOff = true;
		IsCutOff = !_services.Results.Recover(_files.Paths);
		return Task.CompletedTask;
	}

	/// <inheritdoc />
	public override async Task DiscardAsync()
	{
		try
		{
			await RecoverAsync().ConfigureAwait(false);
		}
		catch (Exception ex) when (IsRefusal(ex))
		{
			Log.Write(LogLevel.Debug, "Undoing a save failed.", ex);
		}

		// What undoes a save is in the working folder. The next start of the daemon tries again.
		if (IsCutOff) Log.Write(LogLevel.Warning, "The save that was cut off could not be undone yet.");
		else _files.Discard(_services.Files, Log);
	}

	/// <inheritdoc />
	public override async Task<Problem?> RunAsync(CancellationToken ct)
	{
		try
		{
			return await ProduceAsync(ct).ConfigureAwait(false);
		}
		catch (Exception ex) when (IsRefusal(ex))
		{
			Log.Write(LogLevel.Debug, "Writing failed.", ex);
			if (DiskFullProblem.Caused(ex)) return new DiskFullProblem(_writing);
			if (_writing != Plan.PresentationPath)
			{
				if (_services.Files.CanWriteTo(_writing)) throw;
				return new NotWritableProblem(_writing);
			}

			if (!_services.Files.DirectoryExists(SaveFolder) || !_services.Files.CanWriteTo(SaveFolder))
				return new PresentationProblem.FolderNotWritable(SaveFolder);
			if (IsHeld(Plan.PresentationPath)) return new PresentationProblem.Locked(Plan.PresentationPath);
			throw;
		}
	}

	private string SaveFolder => Path.GetDirectoryName(Plan.PresentationPath)!;

	private async Task<Problem?> ProduceAsync(CancellationToken ct)
	{
		// Held until the worksheet stops, so a program that has it open is noticed before any work is done and none can
		// write to it meanwhile.
		_writing = Plan.PresentationPath;
		await RecoverAsync().ConfigureAwait(false);
		if (IsCutOff) return new PresentationProblem.FolderNotWritable(SaveFolder);
		using var file = _services.Results.Open(_files.Paths);
		if (!file.Exists && !_services.Files.CanWriteTo(SaveFolder))
			return new PresentationProblem.FolderNotWritable(SaveFolder);
		_writing = _files.Folder;

		if (!(await ReadRecordsAsync(ct).ConfigureAwait(false)).TryGet(out var sheet, out var problem))
			return problem;
		Log.Write(LogLevel.Information, new WorksheetRead(sheet.Records.Count));

		var templateId = Plan.Template.Presentation;
		var loaded = await _services.Presentations.OpenPresentationReadOnlyAsync(templateId, ct)
			.ConfigureAwait(false);
		if (!loaded.TryGet(out var template, out problem)) return problem;

		// Kept open for the rest of the run: every slide is copied out of it.
		using var templateHandle = template;
		var index = Plan.Template.Slide.Index;
		if (index > template.SlideCount) return new TemplateProblem.InvalidSlide(templateId.Path, index);
		return await GoOnAsync(file, sheet, template.Slides.ElementAt(index - 1), ct).ConfigureAwait(false);
	}

	// Makes the slides that the file does not have yet.
	private async Task<Problem?> GoOnAsync(IPresentationFile file, SheetRows sheet, ReadOnlySlide source,
		CancellationToken ct)
	{
		var files = _services.Files;
		var template = Plan.Template;
		var total = sheet.Records.Count;
		Presentation? working = null;
		try
		{
			var state = State;
			// A file this worksheet did not begin is an older result, which stays until the first save.
			if (state.HasFile && file.Exists && !file.Read().TryGet(out working, out var problem)) return problem;

			if (state.Total is { } before && before != total)
				Log.Write(LogLevel.Information, new WorksheetRowsChanged(before, total));

			// The slides are counted, never compared: slide n is row n.
			var kept = working?.SlideCount ?? 0;
			if (kept == 0 && total == 0)
			{
				_files.Discard(files, Log);
				Log.Write(LogLevel.Information, new WorksheetNothingToCreate());
				await SaveAsync(new WorksheetState(0, 0), 0).ConfigureAwait(false);
				return null;
			}

			if (kept < total && working?.Accepts(source) == false)
				return new TemplateProblem.Changed(template.Presentation.Path, template.Slide.Index);

			var (warned, missing) = await BeginAsync(state, sheet, source, kept, working is not null)
				.ConfigureAwait(false);

			// Pictures that waited for a save that never came belong to slides that are made again.
			_files.Discard(files, Log);
			if (kept < total)
			{
				files.CreateDirectory(_files.Folder);
				if (working is null)
				{
					var created = await CreateWorkingAsync(template.Presentation, ct).ConfigureAwait(false);
					if (!created.TryGet(out working, out problem)) return problem;
				}

				await MakeSlidesAsync(file, working, source, sheet, kept, warned, missing, ct).ConfigureAwait(false);
			}

			Log.Write(LogLevel.Information, new WorksheetSaved(Plan.PresentationPath));
			_files.Discard(files, Log);
			return null;
		}
		finally
		{
			working?.Dispose();
		}
	}

	// Tells what is known before the first new slide, and stores it with the slides that are kept.
	private async Task<(List<int> Warned, string[] Missing)> BeginAsync(WorksheetState state, SheetRows sheet,
		ReadOnlySlide source, int kept, bool hasFile)
	{
		var total = sheet.Records.Count;
		var isDone = kept >= total;
		if (!hasFile && state.Saved > 0) Log.Write(LogLevel.Information, new WorksheetStartedOver());

		// The warnings of the slides that are made again go with them.
		var warned = (state.Warned ?? []).Where(slide => slide <= kept).ToList();
		if (!isDone && source.Uncopyable.Count > 0 && !warned.Contains(0))
		{
			Log.Write(LogLevel.Warning, new WorksheetSlideLinksRemoved());
			warned.Add(0);
		}

		// Slides that are all there were checked when they were made.
		var missing = isDone ? state.Missing ?? [] : TellMissing(sheet, source, state.Missing);
		await SaveAsync(new WorksheetState(kept, Math.Max(total, kept), hasFile, [.. warned], missing),
				warned.Count + missing.Length)
			.ConfigureAwait(false);
		return (warned, missing);
	}

	private bool IsHeld(string path)
	{
		if (!_services.Files.FileExists(path)) return false;

		try
		{
			_services.Files.LockFile(path).Dispose();
			return false;
		}
		catch (Exception ex) when (IsRefusal(ex))
		{
			return true;
		}
	}

	private static bool IsRefusal(Exception exception)
	{
		return exception is IOException or UnauthorizedAccessException;
	}

	// The rows of the run with their numbers in the worksheet, and its headers.
	private sealed record SheetRows(
		IReadOnlyList<int> Numbers,
		Records Records,
		IReadOnlyList<IReadOnlySet<ColumnIdentifier>> Errors,
		IReadOnlyDictionary<ColumnIdentifier, int> Headers,
		IReadOnlySet<ColumnIdentifier> Duplicates);

	#region Files

	// The rows are read at once and the workbook closed, so the user can edit it while the slides are made.
	private async Task<Result<SheetRows>> ReadRecordsAsync(CancellationToken ct)
	{
		var (book, sheet, columns, filter) = Plan.Source;
		var opened = await _services.Workbooks.OpenWorkbookAsync(book, ct).ConfigureAwait(false);
		if (!opened.TryGet(out var workbook, out var problem)) return problem;

		using (workbook)
		{
			((GenerationRun)Workflow).TellOpened(this);
			if (workbook.GetWorksheet(sheet) is not { } worksheet)
				return new WorksheetProblem.NotFound(book.Path, sheet.Name);
			if (filter is { IsValid: false }) return new WorksheetProblem.InvalidRowFilter(book.Path, sheet.Name);

			var headers = WorksheetRows.FilterColumns(WorksheetRows.BuildHeaderToIndexMap(worksheet), columns);
			var duplicates = WorksheetRows.Duplicates(worksheet);
			var count = Math.Max(0, worksheet.RowCount - 1);
			var rows = (filter?.GetIndices(count) ?? Enumerable.Range(1, count)).ToList();
			return new SheetRows(rows, WorksheetRows.ReadRows(worksheet, headers, rows),
				WorksheetRows.ReadErrors(worksheet, headers, rows), headers, duplicates);
		}
	}

	// The template without its slides, in memory.
	private async Task<Result<Presentation>> CreateWorkingAsync(PresentationIdentifier template, CancellationToken ct)
	{
		var opened = await _services.Presentations.OpenPresentationAsync(template, ct).ConfigureAwait(false);
		if (opened.Value is not { } presentation) return opened;

		if (presentation.IsWriteProtected) presentation.RemoveWriteProtection();
		while (presentation.SlideCount > 0) presentation.RemoveSlideAt(presentation.SlideCount - 1);
		return opened;
	}

	#endregion

	#region Slides

	private async Task MakeSlidesAsync(IPresentationFile file, Presentation working, ReadOnlySlide source,
		SheetRows sheet, int kept, List<int> warned, string[] missing, CancellationToken ct)
	{
		var records = sheet.Records;
		var total = records.Count;
		var images = ((GenerationRun)Workflow).Images;
		var picker = new PicturePicker(_services.Files, _services.ImageLoader, _services.Cropper, images,
			Plan.AllowLocalPaths);
		var placeholders = source.Placeholders
			.Concat(Plan.FillNotes ? source.NotePlaceholders : [])
			.ToHashSet(StringComparer.Ordinal);
		var clock = new SaveClock(_services.Time);
		var saved = kept;
		var done = kept;
		await using var pictures = new PictureQueue(picker, records, kept, PrefetchRows,
			i => Log.At("row", sheet.Numbers[i]),
			(i, stage) => Report(sheet.Numbers[i], RowStatus.Processing, stage), ct);

		async Task SaveSlidesAsync()
		{
			_writing = Plan.PresentationPath;
			if (!State.HasFile) file.Replace();
			// The warnings go first: should the process die before the state is saved, the slides are counted from the
			// file, and these say what went wrong on them.
			await StoreAsync(new WorksheetState(saved, total, true, [.. warned], missing)).ConfigureAwait(false);
			clock.Time(() => file.Save(working));
			saved = done;
			_writing = _files.Folder;
			await SaveAsync(new WorksheetState(saved, total, true, [.. warned], missing), warned.Count + missing.Length)
				.ConfigureAwait(false);
		}

		try
		{
			for (var i = kept; i < total; i++)
			{
				// Pausing is cancelling: the worksheet stops between slides and goes on from what it saved.
				ct.ThrowIfCancellationRequested();

				var number = i + 1;
				// The number in the worksheet, before the filter; the slide is the position in the presentation.
				var row = sheet.Numbers[i];
				var log = Log.At("row", row);
				Report(row, RowStatus.Processing);
				PrefetchAhead(records, i, images);

				var slide = working.AddSlide(source);
				if (!FillTexts(slide, records[i], sheet.Errors[i], placeholders, log)) warned.Add(number);

				var unplaced = await PlacePicturesAsync(pictures, slide, records[i], log).ConfigureAwait(false);
				warned.AddRange(Enumerable.Repeat(number, unplaced));
				done = number;
				// Live progress only: the saved position must never run ahead of the presentation.
				Show(new WorksheetState(done, total), warned.Count + missing.Length);
				log.Write(LogLevel.Information, new RowDone(number));

				if (done == total || clock.IsDue)
				{
					Report(row, RowStatus.Processing, RowStage.SavingSlide);
					await SaveSlidesAsync().ConfigureAwait(false);
				}

				Report(row, RowStatus.Done, slide: number);
			}
		}
		catch (OperationCanceledException) when (ct.IsCancellationRequested && done > saved)
		{
			// Keep every finished slide. The interrupted one may be half filled, so it goes.
			try
			{
				while (working.SlideCount > done) working.RemoveSlideAt(working.SlideCount - 1);
				await SaveSlidesAsync().ConfigureAwait(false);
			}
			catch (Exception ex) when (!DiskFullProblem.Caused(ex))
			{
				Log.Write(LogLevel.Warning, "Could not save on pause; the slides since the last save will be remade.",
					ex);
			}

			throw;
		}
	}

	// Whether every placeholder has a text.
	private bool FillTexts(Slide slide, IReadOnlyDictionary<ColumnIdentifier, string> record,
		IReadOnlySet<ColumnIdentifier> errors, HashSet<string> placeholders, ILog log)
	{
		var texts = BuildRowTexts(record, errors, Plan.TextInstructions);
		var values = texts.ToDictionary(text => text.Key, text => text.Value.Value);
		foreach (var box in slide.TextBoxes) _services.Text.Compose(box, values);
		if (Plan.FillNotes && slide.Notes is { } notes) _services.Text.Compose(notes, values);

		var named = placeholders.Where(texts.ContainsKey).Select(name => (Name: name, Text: texts[name])).ToList();
		var filled = named.Where(item => item.Text.Column is not null)
			.Select(item => new FilledText(item.Name, item.Text.Column!, item.Text.Skipped)).ToList();
		if (filled.Count > 0) log.Write(LogLevel.Information, new RowTextsFilled(filled));

		// Columns the worksheet does not have were told once for the whole worksheet.
		var missing = named.Where(item => item.Text is { Column: null, Skipped.Count: > 0 })
			.Select(item => new MissingText(item.Name, item.Text.Skipped)).ToList();
		if (missing.Count > 0) log.Write(LogLevel.Warning, new RowTextsMissing(missing));
		return missing.Count == 0;
	}

	// Looks for what the recipe names in the files as they are now, and logs what the log was not told yet.
	private string[] TellMissing(SheetRows sheet, ReadOnlySlide source, string[]? told)
	{
		var found = MissingNames.In(
			(Plan.Source.Workbook.Path, Plan.Source.Worksheet.Name, sheet.Headers, sheet.Duplicates),
			(Plan.Template.Presentation.Path, Plan.Template.Slide.Index, source.Placeholders,
				source.NotePlaceholders, source.Shapes.Where(shape => shape.HasImage).Select(shape => shape.Name)),
			Plan.TextInstructions, Plan.ImageInstructions, Plan.FillNotes);
		foreach (var (key, problem) in found)
			if (told?.Contains(key) != true)
				Log.Write(LogLevel.Warning, problem);
		return [.. found.Select(item => item.Key)];
	}

	private List<PictureFrame> FindFrames(Slide slide)
	{
		// Several shapes may carry the same name: each gets the picture, cropped to its own frame.
		return
		[
			.. from instruction in Plan.ImageInstructions
			from item in slide.Shapes.Select((shape, index) => (Shape: shape, Index: index))
			where item.Shape.HasImage && instruction.Shapes.Contains(item.Shape.Identifier)
			select new PictureFrame(instruction, item.Index, new Size(
				Math.Max(1, (int)Math.Round(item.Shape.Bounds.Width, MidpointRounding.AwayFromZero)),
				Math.Max(1, (int)Math.Round(item.Shape.Bounds.Height, MidpointRounding.AwayFromZero))))
		];
	}

	// The number of pictures that give a warning.
	private async Task<int> PlacePicturesAsync(PictureQueue pictures, Slide slide,
		IReadOnlyDictionary<ColumnIdentifier, string> record, ILog log)
	{
		// Every slide is a copy of the same one, so the first tells the frames of all.
		pictures.Frames ??= FindFrames(slide);
		if (pictures.Frames.Count == 0) return 0;

		var missing = 0;
		var shapes = slide.Shapes.ToList();
		foreach (var (instruction, index, _) in pictures.Frames)
		{
			var shape = shapes[index];
			var picked = await pictures.NextAsync().ConfigureAwait(false);
			await using var image = picked.Image;
			if (image is not null) shape.LinkImage(_files.Store(_services.Files, image));

			// A column the worksheet does not have was told once for the whole worksheet.
			if (picked.Column is null
			    && (picked.Problems.Count > 0 || instruction.Columns.Any(record.ContainsKey)))
			{
				log.Write(LogLevel.Warning, new PictureMissing(shape.Name, picked.IsFallback, picked.Problems));
				missing++;
				continue;
			}

			if (picked.Column is not { } column) continue;

			if (picked.AppFailed)
			{
				log.Write(LogLevel.Warning, new PictureRecovered(shape.Name, picked.Problems));
				missing++;
			}
			else
			{
				foreach (var cause in picked.Problems) log.Write(LogLevel.Information, cause);
			}

			log.Write(LogLevel.Information,
				new PicturePlaced(shape.Name, column, picked.Crop!, picked.Skipped));
		}

		return missing;
	}

	private void Report(int row, RowStatus status, RowStage stage = RowStage.None, int? slide = null)
	{
		Announce(new RowProgressed(Workflow.Name, Plan.WorkbookName, Plan.Name, row, slide, status, stage));
	}

	internal static IReadOnlyDictionary<string, RowText> BuildRowTexts(
		IReadOnlyDictionary<ColumnIdentifier, string> rowValues, IReadOnlySet<ColumnIdentifier> errors,
		IReadOnlyList<TextInstruction> instructions)
	{
		var result = new Dictionary<string, RowText>();
		foreach (var instruction in instructions)
		{
			var text = RowValues.GetText(rowValues, errors, instruction.Columns);
			foreach (var placeholder in instruction.Placeholders) result[placeholder] = text;
		}

		return result;
	}

	private void PrefetchAhead(Records records, int currentIndex, ImageCache images)
	{
		if (Plan.ImageInstructions.Count == 0) return;

		var last = Math.Min(currentIndex + PrefetchRows, records.Count - 1);
		for (var r = currentIndex + 1; r <= last; r++)
			foreach (var instruction in Plan.ImageInstructions)
				if (ImageSourcePolicy.Classify(
					    RowValues.GetSource(records[r], instruction.Columns),
					    Plan.AllowLocalPaths,
					    out var url) == ImageSourceKind.Url)
					images.Prefetch(url!);
	}

	#endregion
}
