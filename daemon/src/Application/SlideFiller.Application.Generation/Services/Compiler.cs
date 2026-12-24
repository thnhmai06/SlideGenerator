/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: Compiler.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Application.Documents.Logic;
using SlideFiller.Application.Documents.Ports;
using SlideFiller.Application.Generation.Logic;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Storage.Ports;
using SlideFiller.Application.Workflows.Services;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Domain.Generation.Pictures;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Shared;

namespace SlideFiller.Application.Generation.Services;

/// <summary>Tells which files a request would give and what is in their way.</summary>
public interface ICompiler
{
	/// <summary>Reads the files of a request and lists its presentations, creating nothing.</summary>
	/// <param name="request">What the user asks for.</param>
	/// <param name="ct">Cancels the reading.</param>
	/// <returns>What is wrong with the run and one entry for each chosen worksheet.</returns>
	Task<Compilation> CompileAsync(GenerationRequest request, CancellationToken ct = default);
}

/// <inheritdoc cref="ICompiler" />
internal sealed class Compiler(
	Runtime runtime,
	IWorkbookService workbooks,
	IPresentationService presentations,
	IFileStore files) : ICompiler
{
	/// <inheritdoc />
	public async Task<Compilation> CompileAsync(GenerationRequest request,
		CancellationToken ct = default)
	{
		var chosen = request.Recipe.Mappings
			.SelectMany(mapping => mapping.Sources.Select(source => (Mapping: mapping, Source: source)))
			.ToList();

		// Each file is read once, however many worksheets and mappings name it.
		var books = chosen.GroupBy(item => item.Source.Workbook).ToDictionary(group => group.Key,
			group => Task.Run(() => ReadBookAsync(group.Key, group.Select(item => item.Source.Worksheet), ct), ct));
		var templates = chosen.Select(item => item.Mapping.Template.Presentation).Distinct().ToDictionary(id => id,
			id => Task.Run(() => presentations.SummarizePresentationAsync(id, ct), ct));
		await Task.WhenAll(books.Values.Cast<Task>().Concat(templates.Values)).ConfigureAwait(false);

		var sheets = new List<(int? Records, Sheet? Read, List<Problem> Problems)>(chosen.Count);
		foreach (var (_, source) in chosen)
			sheets.Add(await ReadSheetAsync(source, books[source.Workbook]).ConfigureAwait(false));

		var emptyBooks = chosen.Zip(sheets)
			.GroupBy(pair => pair.First.Source.Workbook.Path, pair => pair.Second.Records,
				StringComparer.OrdinalIgnoreCase)
			.Where(group => group.All(records => records == 0))
			.Select(group => group.Key)
			.ToHashSet(StringComparer.OrdinalIgnoreCase);

		var names = NameParts(chosen.Select(item => item.Source).ToList());
		var outputs = NamePresentations(request, names, sheets.Select(sheet => sheet.Records != 0).ToList());
		var inputs = InputPaths(request.Recipe).ToHashSet(StringComparer.OrdinalIgnoreCase);
		var taken = ActivePresentationPaths();
		var writable = new Dictionary<string, bool>();

		var jobs = new List<CompiledWorksheet>(chosen.Count);
		foreach (var ((((mapping, source), (records, read, problems)), output), (book, sheetName)) in chosen.Zip(sheets)
			         .Zip(outputs).Zip(names))
		{
			var path = source.Workbook.Path;
			var name = source.Worksheet.Name;
			var warnings = new List<Problem>();
			if (records == 0)
			{
				if (emptyBooks.Contains(path)) problems.Add(new WorkbookProblem.NoRows(path));
				else warnings.Add(new WorksheetProblem.NoRows(path, name));
			}

			var template = await templates[mapping.Template.Presentation].ConfigureAwait(false);
			if (CheckTemplate(mapping, template, request.FillNotes) is { } unusable) problems.Add(unusable);
			if (read is not null) warnings.AddRange(Missing(mapping, source, read, template, request.FillNotes));

			// A worksheet without rows makes no file, so nothing can be in the way of one.
			if (records != 0)
			{
				var folder = Path.GetDirectoryName(output) ?? string.Empty;
				if (!writable.TryGetValue(folder, out var canWrite))
					writable[folder] = canWrite = files.CanWriteTo(folder);
				if (!canWrite) problems.Add(new PresentationProblem.FolderNotWritable(folder));
				if (inputs.Contains(output)) problems.Add(new PresentationProblem.OverwritesInput(output));
				if (taken.Contains(output)) problems.Add(new PresentationProblem.UsedByAnotherRun(output));
				if (files.FileExists(output)) warnings.Add(new PresentationProblem.WillOverwrite(output));
			}

			warnings.AddRange(mapping.Images.Select(image => image.FallbackImagePath).OfType<string>().Distinct()
				.Where(fallback => !files.FileExists(fallback))
				.Select(fallback => new FallbackNotFound(fallback)));

			jobs.Add(new CompiledWorksheet(path, name, output, records, problems, warnings)
				{ WorkbookName = book, Name = sheetName });
		}

		var whole = new List<Problem>();
		if (string.IsNullOrWhiteSpace(request.Name)) whole.Add(new GenerationProblem.NameMissing());
		else if (runtime.IsTaken(request.Name)) whole.Add(new GenerationProblem.NameTaken(request.Name));
		return new Compilation(whole, jobs);
	}

	#region Reading

	/// <summary>What each worksheet holds, <see langword="null" /> for one the workbook does not have.</summary>
	private async Task<Result<IReadOnlyDictionary<WorksheetIdentifier, Sheet?>>> ReadBookAsync(
		WorkbookIdentifier identifier, IEnumerable<WorksheetIdentifier> worksheets, CancellationToken ct)
	{
		var opened = await workbooks.OpenWorkbookAsync(identifier, ct).ConfigureAwait(false);
		if (!opened.TryGet(out var workbook, out var problem)) return problem;

		using (workbook)
		{
			// The first row holds the headers.
			return worksheets.Distinct().ToDictionary(id => id,
				id => workbook.GetWorksheet(id) is { } sheet
					? new Sheet(Math.Max(0, sheet.RowCount - 1), WorksheetRows.BuildHeaderToIndexMap(sheet),
						WorksheetRows.Duplicates(sheet))
					: null);
		}
	}

	private static async Task<(int? Records, Sheet? Read, List<Problem> Problems)> ReadSheetAsync(
		WorksheetSource source, Task<Result<IReadOnlyDictionary<WorksheetIdentifier, Sheet?>>> book)
	{
		var path = source.Workbook.Path;
		var name = source.Worksheet.Name;
		var problems = new List<Problem>();
		int? records = null;
		Sheet? read = null;

		if (!(await book.ConfigureAwait(false)).TryGet(out var rows, out var problem))
			problems.Add(problem);
		else if ((read = rows[source.Worksheet]) is null)
			problems.Add(new WorksheetProblem.NotFound(path, name));
		else if (source.RowFilter is not { IsValid: false })
			records = source.RowFilter?.GetIndices(read.Rows).Count() ?? read.Rows;

		if (source.RowFilter is { IsValid: false })
			problems.Add(new WorksheetProblem.InvalidRowFilter(path, name));

		return (records, read, problems);
	}

	private static IEnumerable<Problem> Missing(Mapping mapping, WorksheetSource source, Sheet sheet,
		Result<PresentationSummary> template, bool fillNotes)
	{
		var index = mapping.Template.Slide.Index;
		if (!template.TryGet(out var summary, out _) || index > summary.Slides.Count) return [];

		var slide = summary.Slides[index - 1];
		return MissingNames.In(
				(source.Workbook.Path, source.Worksheet.Name,
					WorksheetRows.FilterColumns(sheet.Headers, source.UsedColumns), sheet.Duplicates),
				(mapping.Template.Presentation.Path, index, slide.Placeholders, slide.NotePlaceholders,
					slide.Shapes.Select(shape => shape.Name)),
				mapping.Texts, mapping.Images, fillNotes)
			.Select(found => found.Problem);
	}

	private static Problem? CheckTemplate(Mapping mapping, Result<PresentationSummary> template, bool fillNotes)
	{
		if (!template.TryGet(out var summary, out var problem)) return problem;

		var (path, index) = (mapping.Template.Presentation.Path, mapping.Template.Slide.Index);
		if (index > summary.Slides.Count) return new TemplateProblem.InvalidSlide(path, index);

		var slide = summary.Slides[index - 1];
		var placeholders = mapping.Texts.SelectMany(text => text.Placeholders)
			.ToHashSet(StringComparer.OrdinalIgnoreCase);
		var shapes = mapping.Images.SelectMany(image => image.Shapes).Select(shape => shape.Name).ToHashSet();
		var replaces = slide.Placeholders.Any(placeholders.Contains)
		               || (fillNotes && slide.NotePlaceholders.Any(placeholders.Contains))
		               || slide.Shapes.Any(shape => shapes.Contains(shape.Name));

		return replaces ? null : new TemplateProblem.NothingToReplace(path, index);
	}

	#endregion

	#region Outputs

	/// <summary>
	///     What the workbook and the worksheet of every source are called in the run: a workbook by its file name, and
	///     equal names told apart by a number, in the order of the recipe.
	/// </summary>
	private static List<(string Workbook, string Worksheet)> NameParts(IReadOnlyList<WorksheetSource> sources)
	{
		var paths = sources.Select(source => source.Workbook.Path).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
		var books = paths.Zip(Naming.Unique(
				[.. paths.Select(path => Path.GetFileNameWithoutExtension(path).Normalize())]))
			.ToDictionary(pair => pair.First, pair => pair.Second, StringComparer.OrdinalIgnoreCase);

		var names = sources.Select(source => (Workbook: books[source.Workbook.Path], Worksheet: "")).ToList();
		foreach (var book in names.Index().GroupBy(item => item.Item.Workbook))
		{
			var at = book.Select(item => item.Index).ToList();
			var sheets = Naming.Unique([.. at.Select(i => sources[i].Worksheet.Name.Normalize())]);
			for (var i = 0; i < at.Count; i++) names[at[i]] = (book.Key, sheets[i]);
		}

		return names;
	}

	/// <summary>
	///     The presentation of every worksheet, after its names. Only when two that make a file end up on the same path,
	///     as names with forbidden characters may, the later one gets a number.
	/// </summary>
	private static List<string> NamePresentations(GenerationRequest request,
		IReadOnlyList<(string Workbook, string Worksheet)> names, IReadOnlyList<bool> makesFile)
	{
		var extension = $".{request.PresentationType.ToString().ToLowerInvariant()}";
		var outputs = names.Select(name => Path.Combine(request.SaveFolder, Naming.SanitizeFileName(name.Workbook),
				Naming.SanitizeFileName(name.Worksheet) + extension))
			.ToList();
		var making = outputs.Index().Where(item => makesFile[item.Index]).ToList();
		var unique = Naming.Unique([.. making.Select(item => item.Item)],
			(path, number) => $"{path[..^extension.Length]} ({number}){extension}");
		for (var i = 0; i < making.Count; i++) outputs[making[i].Index] = unique[i];

		return outputs;
	}

	private sealed record Sheet(
		int Rows,
		IReadOnlyDictionary<ColumnIdentifier, int> Headers,
		IReadOnlySet<ColumnIdentifier> Duplicates);

	/// <summary>The files a request reads: its workbooks, templates and fallback pictures.</summary>
	private static IEnumerable<string> InputPaths(Recipe recipe)
	{
		return recipe.Mappings.SelectMany(mapping => (IEnumerable<string>)
		[
			mapping.Template.Presentation.Path,
			.. mapping.Sources.Select(source => source.Workbook.Path),
			.. mapping.Images.Select(image => image.FallbackImagePath).OfType<string>()
		]);
	}

	/// <summary>The presentation paths of worksheets that have not finished, in runs that have not finished.</summary>
	private HashSet<string> ActivePresentationPaths()
	{
		return runtime.All
			.OfType<GenerationRun>()
			.SelectMany(workflow => workflow.Jobs.OfType<WorksheetJob>())
			.Where(job => job.Status.CanStop)
			.Select(job => job.Plan.PresentationPath)
			.ToHashSet(StringComparer.OrdinalIgnoreCase);
	}

	#endregion
}
