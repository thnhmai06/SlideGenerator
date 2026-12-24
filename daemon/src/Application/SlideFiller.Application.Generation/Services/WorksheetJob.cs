/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: WorksheetJob.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using SlideFiller.Application.Documents.Logic;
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
			state => new JobProgress(state.Saved, state.Total))
	{
		Plan = output;
		_services = services;
		_files = new WorksheetFiles(output.PresentationPath, folder);
		_writing = folder;
	}

	/// <summary>The output this worksheet produces.</summary>
	public PresentationPlan Plan { get; }

	/// <inheritdoc />
	public override Task DiscardAsync()
	{
		_files.Discard(_services.Files, Log);
		return Task.CompletedTask;
	}

	/// <inheritdoc />
	public override async Task<Problem?> RunAsync(CancellationToken ct)
	{
		try
		{
			return await ProduceAsync(ct).ConfigureAwait(false);
		}
		catch (IOException ex) when (DiskFullProblem.Caused(ex))
		{
			Log.Write(LogLevel.Debug, "Writing failed.", ex);
			return new DiskFullProblem(_writing);
		}
	}

	private async Task<Problem?> ProduceAsync(CancellationToken ct)
	{
		var files = _services.Files;

		// Held until the result replaces this file, so a program that has it open is noticed before any work is done
		// and none can open it meanwhile.
		string? older = null;
		IDisposable? held = null;
		if (files.FileExists(Plan.PresentationPath))
			try
			{
				older = Hash(Plan.PresentationPath);
				held = files.LockFile(Plan.PresentationPath);
			}
			catch (Exception ex) when (IsRefusal(ex))
			{
				return new PresentationProblem.Locked(Plan.PresentationPath);
			}

		using var lockOfOlder = held;
		// The same for the file the pictures were being joined into.
		if (IsHeld(_files.Partial)) return new PresentationProblem.Locked(_files.Partial);

		if (!(await ReadRecordsAsync(ct).ConfigureAwait(false)).TryGet(out var sheet, out var problem))
			return problem;
		var records = sheet.Records;
		Log.Write(LogLevel.Information, new WorksheetRead(records.Count));

		var templateId = Plan.Template.Presentation;
		var loaded = await _services.Presentations.OpenPresentationReadOnlyAsync(templateId, ct)
			.ConfigureAwait(false);
		if (!loaded.TryGet(out var template, out problem)) return problem;

		// Kept open for the rest of the run: every slide is copied out of it.
		using var templateHandle = template;
		var index = Plan.Template.Slide.Index;
		if (index > template.SlideCount) return new TemplateProblem.InvalidSlide(templateId.Path, index);
		var source = template.Slides.ElementAt(index - 1);

		// A join that cannot go on has the slides made again, once.
		var restarted = false;
		while (true)
		{
			_writing = _files.Folder;
			Presentation? working = null;
			try
			{
				if (files.FileExists(_files.Light))
				{
					var opened = await OpenWorkingAsync(_files.Light, ct).ConfigureAwait(false);
					// A file another program holds is still good; any other that cannot be read counts as gone.
					if (!opened.TryGet(out working, out problem) && problem is TemplateProblem.Locked)
						return new PresentationProblem.Locked(_files.Light);
				}

				var state = State;
				// Without a partial file left, a result that is not the older one is the one this worksheet moved.
				var next = Continuation.Of(state.Saved, records.Count, working?.SlideCount,
					state.Replacing is { } replaced && older is not null && older != replaced &&
					!files.FileExists(_files.Partial));

				if (state.Total is { } before && before != records.Count)
					Log.Write(LogLevel.Information, new WorksheetRowsChanged(before, records.Count));

				switch (next)
				{
					case Continuation.Done:
						Log.Write(LogLevel.Information, new WorksheetSaved(Plan.PresentationPath));
						_files.Discard(files, Log);
						return null;
					case Continuation.NothingToCreate:
						working?.Dispose();
						working = null;
						_files.Discard(files, Log);
						Log.Write(LogLevel.Information, new WorksheetNothingToCreate());
						await SaveAsync(new WorksheetState(0, 0), 0).ConfigureAwait(false);
						return null;
					// Pictures of the kept slides may be in the partial file only, which takes no further slide.
					case Continuation.GoOn when files.FileExists(_files.Join.ZipDirectory) && !TakePicturesBack():
						working!.Dispose();
						working = null;
						await StartOverAsync(records.Count, state.Missing).ConfigureAwait(false);
						continue;
				}

				var kept = next switch
				{
					Continuation.GoOn goOn => goOn.Kept,
					Continuation.Move move => move.Kept,
					_ => 0
				};
				if (next is Continuation.GoOn && !working!.Accepts(source))
					return new TemplateProblem.Changed(templateId.Path, index);
				if (next is Continuation.NewFile { StartedOver: true })
					Log.Write(LogLevel.Information, new WorksheetStartedOver());

				// The warnings of the slides that are made again go with them.
				var warned = (state.Warned ?? []).Where(slide => slide <= kept).ToList();
				if (next is not Continuation.Move && source.Uncopyable.Count > 0 && !warned.Contains(0))
				{
					Log.Write(LogLevel.Warning, new WorksheetSlideLinksRemoved());
					warned.Add(0);
				}

				// Slides that are only moved were checked when they were made.
				var missing = next is Continuation.Move ? state.Missing ?? [] : TellMissing(sheet, source, state.Missing);

				// Before the working file is touched, so that the state is never ahead of it.
				var total = Math.Max(records.Count, kept);
				await SaveAsync(new WorksheetState(kept, total, null, [.. warned], missing),
						warned.Count + missing.Length)
					.ConfigureAwait(false);

				if (next is Continuation.NewFile)
				{
					working?.Dispose();
					working = null;
					_files.Discard(files, Log);
					var created = await CreateWorkingAsync(templateId.Path, ct).ConfigureAwait(false);
					if (!created.TryGet(out working, out problem)) return problem;
				}

				var dropped = working!.SlideCount > kept;
				while (working.SlideCount > kept) working.RemoveSlideAt(working.SlideCount - 1);

				if (next is not Continuation.Move)
					await MakeSlidesAsync(working, source, sheet, kept, warned, missing, ct).ConfigureAwait(false);
				else if (dropped)
					_files.Save(files, working);

				working.Dispose();
				working = null;

				if (!JoinPictures(ct))
				{
					if (restarted) throw new InvalidDataException("The pictures cannot be joined into the presentation.");
					restarted = true;
					await StartOverAsync(records.Count, missing).ConfigureAwait(false);
					continue;
				}

				// Saved first: should the process die around the move, this tells the older result from the new one.
				await SaveAsync(new WorksheetState(total, total, older ?? "", [.. warned], missing),
						warned.Count + missing.Length)
					.ConfigureAwait(false);

				// Windows does not replace a file that is open, so the lock is given up for the move. When another program
				// gets in between, the move fails and the next run only has to do it again.
				held?.Dispose();
				try
				{
					files.MoveFile(_files.Partial, Plan.PresentationPath, true);
				}
				catch (Exception ex) when (IsRefusal(ex))
				{
					return new PresentationProblem.Locked(Plan.PresentationPath);
				}

				Log.Write(LogLevel.Information, new WorksheetSaved(Plan.PresentationPath));
				_files.Discard(files, Log);
				return null;
			}
			catch (Exception ex) when (IsRefusal(ex) && !DiskFullProblem.Caused(ex) && IsHeld(_files.Partial))
			{
				return new PresentationProblem.Locked(_files.Partial);
			}
			finally
			{
				working?.Dispose();
			}
		}
	}

	// Drops everything made so far and what was counted for it; the names already told stay told.
	private async Task StartOverAsync(int total, string[]? missing)
	{
		Log.Write(LogLevel.Information, new WorksheetStartedOver());
		_files.Discard(_services.Files, Log);
		await SaveAsync(new WorksheetState(0, total, null, [], missing), missing?.Length ?? 0)
			.ConfigureAwait(false);
	}

	// Appends the pictures to the partial file, chunk by chunk. False when the slides have to be made again.
	private bool JoinPictures(CancellationToken ct)
	{
		ct.ThrowIfCancellationRequested();
		_writing = _files.Partial;
		if (Path.GetDirectoryName(_files.Partial) is { } folder) _services.Files.CreateDirectory(folder);
		try
		{
			if (_services.Pictures.Open(_files.Join) is not { } join) return false;

			var clock = new SaveClock(_services.Time);
			while (join.AddChunk())
			{
				if (ct.IsCancellationRequested)
				{
					// Pausing keeps the chunk under way.
					try
					{
						join.MakeDurable();
					}
					catch (Exception ex) when (!DiskFullProblem.Caused(ex))
					{
						Log.Write(LogLevel.Warning, "Could not save on pause; the last pictures will be added again.", ex);
					}

					ct.ThrowIfCancellationRequested();
				}

				if (clock.IsDue) clock.Time(join.MakeDurable);
			}

			join.MakeDurable();
			return true;
		}
		catch (InvalidDataException ex)
		{
			Log.Write(LogLevel.Debug, "The pictures could not be joined.", ex);
			return false;
		}
	}

	// Undoes a join, for a worksheet that got more rows since. False when the slides have to be made again.
	private bool TakePicturesBack()
	{
		try
		{
			return _services.Pictures.TakeBack(_files.Join);
		}
		catch (InvalidDataException ex)
		{
			Log.Write(LogLevel.Debug, "The pictures could not be taken back.", ex);
			return false;
		}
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

	private string Hash(string path)
	{
		using var stream = _services.Files.OpenRead(path);
		return Convert.ToHexString(SHA256.HashData(stream));
	}

	// The rows of the run with their numbers in the worksheet, and its headers.
	private sealed record SheetRows(
		IReadOnlyList<int> Numbers,
		Records Records,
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
			return new SheetRows(rows, WorksheetRows.ReadRows(worksheet, headers, rows), headers, duplicates);
		}
	}

	private async Task<Result<Presentation>> OpenWorkingAsync(string path, CancellationToken ct)
	{
		var opened = await _services.Presentations
			.OpenPresentationAsync(new PresentationIdentifier(path), ct).ConfigureAwait(false);
		if (opened.Value is { IsWriteProtected: true } protectedFile) protectedFile.RemoveWriteProtection();
		return opened;
	}

	// A copy of the template without its slides.
	private async Task<Result<Presentation>> CreateWorkingAsync(string template, CancellationToken ct)
	{
		_services.Files.CreateDirectory(_files.Folder);
		_services.Files.CopyFile(template, _files.Light, true);

		var opened = await OpenWorkingAsync(_files.Light, ct).ConfigureAwait(false);
		if (opened.Value is { } presentation)
			while (presentation.SlideCount > 0)
				presentation.RemoveSlideAt(presentation.SlideCount - 1);
		return opened;
	}

	#endregion

	#region Slides

	private async Task MakeSlidesAsync(Presentation working, ReadOnlySlide source, SheetRows sheet, int kept,
		List<int> warned, string[] missing, CancellationToken ct)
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

		async Task SaveWorkingAsync()
		{
			clock.Time(() => _files.Save(_services.Files, working));
			saved = done;
			await SaveAsync(new WorksheetState(saved, total, null, [.. warned], missing), warned.Count + missing.Length)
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

				var values = BuildRowTextValues(records[i], Plan.TextInstructions);
				foreach (var box in slide.TextBoxes) _services.Text.Compose(box, values);
				if (Plan.FillNotes && slide.Notes is { } notes) _services.Text.Compose(notes, values);
				log.Write(LogLevel.Information, new RowTextsFilled(placeholders.Count(values.ContainsKey)));

				var unplaced = await PlacePicturesAsync(picker, slide, records[i], row, log, ct)
					.ConfigureAwait(false);
				warned.AddRange(Enumerable.Repeat(number, unplaced));
				done = number;
				// Live progress only: the saved position must never run ahead of the working file.
				Show(new WorksheetState(done, total), warned.Count + missing.Length);
				log.Write(LogLevel.Information, new RowDone(number));

				if (done == total || clock.IsDue)
				{
					Report(row, RowStatus.Processing, RowStage.SavingSlide);
					await SaveWorkingAsync().ConfigureAwait(false);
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
				await SaveWorkingAsync().ConfigureAwait(false);
			}
			catch (Exception ex) when (!DiskFullProblem.Caused(ex))
			{
				Log.Write(LogLevel.Warning, "Could not save on pause; the slides since the last save will be remade.",
					ex);
			}

			throw;
		}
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

	// The number of pictures that could not be had.
	private async Task<int> PlacePicturesAsync(PicturePicker picker, Slide slide,
		IReadOnlyDictionary<ColumnIdentifier, string> record, int number, ILog log, CancellationToken ct)
	{
		var missing = 0;
		// Several shapes may carry the same name: each gets the picture, cropped to its own frame.
		foreach (var instruction in Plan.ImageInstructions)
		foreach (var shape in slide.Shapes.Where(s => s.HasImage && instruction.Shapes.Contains(s.Identifier)))
		{
			var size = new Size(
				Math.Max(1, (int)Math.Round(shape.Bounds.Width, MidpointRounding.AwayFromZero)),
				Math.Max(1, (int)Math.Round(shape.Bounds.Height, MidpointRounding.AwayFromZero)));
			var picked = await picker.PickAsync(instruction, record, size,
					_ => Report(number, RowStatus.Processing, RowStage.Downloading),
					() => Report(number, RowStatus.Processing, RowStage.CroppingImage), log, ct)
				.ConfigureAwait(false);
			await using var image = picked.Image;
			if (image is not null) shape.LinkImage(_files.Store(_services.Files, image));

			if (picked.Column is null && picked.Problems.Count > 0)
			{
				log.Write(LogLevel.Warning, new PictureMissing(shape.Name, picked.IsFallback, picked.Problems));
				missing++;
				continue;
			}

			foreach (var cause in picked.Problems) log.Write(LogLevel.Debug, cause);
			if (picked.Column is { } column)
				log.Write(LogLevel.Information, new PicturePlaced(shape.Name, column, picked.Crop!));
		}

		return missing;
	}

	private void Report(int row, RowStatus status, RowStage stage = RowStage.None, int? slide = null)
	{
		Announce(new RowProgressed(Workflow.Name, Plan.WorkbookName, Plan.Name, row, slide, status, stage));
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
