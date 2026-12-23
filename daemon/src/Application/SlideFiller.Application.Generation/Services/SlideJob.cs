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

using System.Drawing;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using SlideFiller.Application.Documents.Logic;
using SlideFiller.Application.Generation.Logic;
using SlideFiller.Application.Generation.Messages;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Application.Workflows.Services;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Shared;
using Records = System.Collections.Generic.List<System.Collections.Generic.IReadOnlyDictionary<
	SlideFiller.Domain.Documents.Workbooks.ColumnIdentifier, string>>;

namespace SlideFiller.Application.Generation.Services;

/// <summary>
///     Turns the records of one worksheet into the slides of one presentation. Each run compares what was saved with
///     what exists and does what is missing.
/// </summary>
public sealed class SlideJob : Workflows.Services.Job<SlideJobState>
{
	private const int PrefetchRows = 3;

	private readonly SlideServices _services;

	internal SlideJob(OutputPlan output, SlideServices services)
		: base(new JobId(output.JobId), "generation.slides",
			state => new JobProgress(state.Saved, state.Total))
	{
		Output = output;
		_services = services;
	}

	/// <summary>The output this job produces.</summary>
	public OutputPlan Output { get; }

	/// <inheritdoc />
	public override Task DiscardAsync()
	{
		JobOutput.DiscardPartial(_services.Files, Output.OutputPath, Log);
		return Task.CompletedTask;
	}

	/// <inheritdoc />
	public override async Task<Problem?> RunAsync(CancellationToken ct)
	{
		var files = _services.Files;

		// Held until the result replaces this file, so a program that has it open is noticed before any work is done
		// and none can open it meanwhile.
		string? older = null;
		IDisposable? held = null;
		if (files.FileExists(Output.OutputPath))
			try
			{
				older = Hash(Output.OutputPath);
				held = files.LockFile(Output.OutputPath);
			}
			catch (Exception ex) when (IsRefusal(ex))
			{
				return new OutputProblem.Locked(Output.OutputPath);
			}

		using var lockOfOlder = held;

		if (!(await ReadRecordsAsync(ct).ConfigureAwait(false)).TryGet(out var records, out var problem))
			return problem;
		Log.Write(LogLevel.Information, new JobRead(records.Count));

		var templateId = Output.Template.Presentation;
		var loaded = await _services.Presentations.OpenPresentationReadOnlyAsync(templateId, ct)
			.ConfigureAwait(false);
		if (!loaded.TryGet(out var template, out problem)) return problem;

		// Kept open for the rest of the run: every slide is copied out of it.
		using var templateHandle = template;
		var index = Output.Template.Slide.Index;
		if (index > template.SlideCount) return new TemplateProblem.InvalidSlide(templateId.Path, index);
		var source = template.Slides.ElementAt(index - 1);

		var partial = JobOutput.GetPartialPath(Output.OutputPath);
		Presentation? working = null;
		try
		{
			if (files.FileExists(partial))
			{
				var opened = await OpenWorkingAsync(partial, ct).ConfigureAwait(false);
				// A file another program holds is still good; any other that cannot be read counts as gone.
				if (!opened.TryGet(out working, out problem) && problem is TemplateProblem.Locked)
					return new OutputProblem.Locked(partial);
			}

			var state = State;
			var next = Continuation.Of(state.Saved, records.Count, working?.SlideCount,
				state.Replacing is { } replaced && older is not null && older != replaced);

			if (state.Total is { } before && before != records.Count)
				Log.Write(LogLevel.Information, new JobRecordsChanged(before, records.Count));

			switch (next)
			{
				case Continuation.Done:
					Log.Write(LogLevel.Information, new JobSaved(Output.OutputPath));
					JobOutput.DiscardPartial(files, Output.OutputPath, Log);
					return null;
				case Continuation.NothingToCreate:
					working?.Dispose();
					working = null;
					JobOutput.DiscardPartial(files, Output.OutputPath, Log);
					Log.Write(LogLevel.Information, new JobNothingToCreate());
					await SaveAsync(new SlideJobState(0, 0), 0).ConfigureAwait(false);
					return null;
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
				Log.Write(LogLevel.Information, new JobStartedOver());

			// The warnings of the slides that are made again go with them.
			var warned = (state.Warned ?? []).Where(slide => slide <= kept).ToList();
			if (next is not Continuation.Move && source.Uncopyable.Count > 0 && !warned.Contains(0))
			{
				Log.Write(LogLevel.Warning, new JobSlideLinksRemoved());
				warned.Add(0);
			}

			// Before the working file is touched, so that the state is never ahead of it.
			var total = Math.Max(records.Count, kept);
			await SaveAsync(new SlideJobState(kept, total, null, [.. warned]), warned.Count).ConfigureAwait(false);

			if (next is Continuation.NewFile)
			{
				working?.Dispose();
				working = null;
				var created = await CreateWorkingAsync(partial, templateId.Path, ct).ConfigureAwait(false);
				if (!created.TryGet(out working, out problem)) return problem;
			}

			var dropped = working!.SlideCount > kept;
			while (working.SlideCount > kept) working.RemoveSlideAt(working.SlideCount - 1);

			if (next is not Continuation.Move)
				await MakeSlidesAsync(working, source, records, kept, warned, ct).ConfigureAwait(false);
			else if (dropped)
				JobOutput.SavePartial(files, working, Output.OutputPath);

			working.Dispose();
			working = null;

			// Saved first: should the process die around the move, this tells the older result from the new one.
			await SaveAsync(new SlideJobState(total, total, older ?? "", [.. warned]), warned.Count)
				.ConfigureAwait(false);

			// Windows does not replace a file that is open, so the lock is given up for the move. When another program
			// gets in between, the move fails and the next run only has to do it again.
			held?.Dispose();
			try
			{
				files.MoveFile(partial, Output.OutputPath, true);
			}
			catch (Exception ex) when (IsRefusal(ex))
			{
				return new OutputProblem.Locked(Output.OutputPath);
			}

			Log.Write(LogLevel.Information, new JobSaved(Output.OutputPath));
			JobOutput.DiscardPartial(files, Output.OutputPath, Log);
			return null;
		}
		finally
		{
			working?.Dispose();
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

	#region Files

	// The records are read at once and the workbook closed, so the user can edit it while the slides are made.
	private async Task<Result<Records>> ReadRecordsAsync(CancellationToken ct)
	{
		var (book, sheet, columns, filter) = Output.Source;
		var opened = await _services.Workbooks.OpenWorkbookAsync(book, ct).ConfigureAwait(false);
		if (!opened.TryGet(out var workbook, out var problem)) return problem;

		using (workbook)
		{
			((GenerationWorkflow)Workflow).TellOpened(this);
			if (workbook.GetWorksheet(sheet) is not { } worksheet)
				return new WorksheetProblem.NotFound(book.Path, sheet.Name);
			if (filter is { IsValid: false }) return new WorksheetProblem.InvalidRowFilter(book.Path, sheet.Name);

			var headers = WorksheetRows.FilterColumns(WorksheetRows.BuildHeaderToIndexMap(worksheet), columns);
			var count = Math.Max(0, worksheet.RowCount - 1);
			var rows = (filter?.GetIndices(count) ?? Enumerable.Range(1, count)).ToList();
			return WorksheetRows.ReadRows(worksheet, headers, rows).ToList();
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
	private async Task<Result<Presentation>> CreateWorkingAsync(string partial, string template, CancellationToken ct)
	{
		if (Path.GetDirectoryName(partial) is { } folder) _services.Files.CreateDirectory(folder);
		_services.Files.CopyFile(template, partial, true);

		var opened = await OpenWorkingAsync(partial, ct).ConfigureAwait(false);
		if (opened.Value is { } presentation)
			while (presentation.SlideCount > 0)
				presentation.RemoveSlideAt(presentation.SlideCount - 1);
		return opened;
	}

	#endregion

	#region Slides

	private async Task MakeSlidesAsync(Presentation working, ReadOnlySlide source, Records records, int kept,
		List<int> warned, CancellationToken ct)
	{
		var total = records.Count;
		var images = ((GenerationWorkflow)Workflow).Images;
		var picker = new PicturePicker(_services.Files, _services.ImageLoader, _services.Cropper, images,
			Output.AllowLocalPaths);
		var placeholders = source.Placeholders
			.Concat(Output.FillComments ? source.CommentPlaceholders : [])
			.ToHashSet(StringComparer.Ordinal);
		var clock = new SaveClock(_services.Time);
		var saved = kept;
		var done = kept;

		async Task SaveWorkingAsync()
		{
			clock.Time(() => JobOutput.SavePartial(_services.Files, working, Output.OutputPath));
			saved = done;
			await SaveAsync(new SlideJobState(saved, total, null, [.. warned]), warned.Count).ConfigureAwait(false);
		}

		try
		{
			for (var i = kept; i < total; i++)
			{
				// Pausing is cancelling: the job stops between slides and goes on from what it saved.
				ct.ThrowIfCancellationRequested();

				var number = i + 1;
				var log = Log.At("slide", number);
				Report(number, SlideStatus.Processing);
				PrefetchAhead(records, i, images);

				working.AddSlide(source);
				var slide = working.Slides.ElementAt(i);

				var values = BuildRowTextValues(records[i], Output.TextInstructions);
				foreach (var shape in slide.Shapes) _services.Text.Compose(shape, values);
				if (slide.Notes is { } notes) _services.Text.Compose(notes, values);
				if (Output.FillComments) slide.FillComments(text => _services.Text.Fill(text, values));
				log.Write(LogLevel.Information, new SlideTextsFilled(placeholders.Count(values.ContainsKey)));

				var missing = await PlacePicturesAsync(picker, slide, records[i], number, log, ct)
					.ConfigureAwait(false);
				warned.AddRange(Enumerable.Repeat(number, missing));
				done = number;
				// Live progress only: the saved position must never run ahead of the working file.
				Show(new SlideJobState(done, total), warned.Count);
				log.Write(LogLevel.Information, new SlideDone());

				if (done == total || clock.IsDue)
				{
					Report(number, SlideStatus.Processing, SlideStage.SavingOutput);
					await SaveWorkingAsync().ConfigureAwait(false);
				}

				Report(number, SlideStatus.Done);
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
			catch (Exception ex)
			{
				Log.Write(LogLevel.Warning, "Could not save on pause; the slides since the last save will be remade.",
					ex);
			}

			throw;
		}
	}

	// The number of pictures that could not be had.
	private async Task<int> PlacePicturesAsync(PicturePicker picker, Slide slide,
		IReadOnlyDictionary<ColumnIdentifier, string> record, int number, ILog log, CancellationToken ct)
	{
		var missing = 0;
		// Several shapes may carry the same name: each gets the picture, cropped to its own frame.
		foreach (var instruction in Output.ImageInstructions)
		foreach (var shape in slide.Shapes.Where(s => instruction.Shapes.Contains(s.Identifier)))
		{
			var size = new Size(
				Math.Max(1, (int)Math.Round(shape.Bounds.Width, MidpointRounding.AwayFromZero)),
				Math.Max(1, (int)Math.Round(shape.Bounds.Height, MidpointRounding.AwayFromZero)));
			var picked = await picker.PickAsync(instruction, record, size,
					_ => Report(number, SlideStatus.Processing, SlideStage.Downloading), ct)
				.ConfigureAwait(false);
			await using var image = picked.Image;
			if (image is not null) shape.SetImage(image);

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

	private void Report(int slide, SlideStatus status, SlideStage stage = SlideStage.None)
	{
		_services.Events.Publish(new SlideProgressed(Workflow.Id, Output.WorkbookId, Id, slide, status, stage));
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
		if (Output.ImageInstructions.Count == 0) return;

		var last = Math.Min(currentIndex + PrefetchRows, records.Count - 1);
		for (var r = currentIndex + 1; r <= last; r++)
			foreach (var instruction in Output.ImageInstructions)
				if (ImageSourcePolicy.Classify(
					    RowValues.GetSource(records[r], instruction.Columns),
					    Output.AllowLocalPaths,
					    out var url) == ImageSourceKind.Url)
					images.Prefetch(url!);
	}

	#endregion
}
