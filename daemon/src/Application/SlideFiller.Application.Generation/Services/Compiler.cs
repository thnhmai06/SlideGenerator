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

using SlideFiller.Application.Documents.Ports;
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
	/// <returns>One entry for each chosen worksheet, in the order of the recipe.</returns>
	Task<IReadOnlyList<CompiledWorksheet>> CompileAsync(GenerationRequest request, CancellationToken ct = default);
}

/// <inheritdoc cref="ICompiler" />
internal sealed class Compiler(
	Runtime runtime,
	IWorkbookService workbooks,
	IPresentationService presentations,
	IFileStore files) : ICompiler
{
	/// <inheritdoc />
	public async Task<IReadOnlyList<CompiledWorksheet>> CompileAsync(GenerationRequest request,
		CancellationToken ct = default)
	{
		var chosen = request.Recipe.Mappings
			.SelectMany(mapping => mapping.Sources.Select(source => (Mapping: mapping, Source: source)))
			.ToList();

		// Each file is read once, however many worksheets and mappings name it.
		var books = chosen.GroupBy(item => item.Source.Workbook).ToDictionary(group => group.Key,
			group => Task.Run(() => CountRowsAsync(group.Key, group.Select(item => item.Source.Worksheet), ct), ct));
		var templates = chosen.Select(item => item.Mapping.Template.Presentation).Distinct().ToDictionary(id => id,
			id => Task.Run(() => presentations.SummarizePresentationAsync(id, ct), ct));
		await Task.WhenAll(books.Values.Cast<Task>().Concat(templates.Values)).ConfigureAwait(false);

		var sheets = new List<(int? Records, List<Problem> Problems)>(chosen.Count);
		foreach (var (_, source) in chosen)
			sheets.Add(await ReadSheetAsync(source, books[source.Workbook]).ConfigureAwait(false));

		var emptyBooks = chosen.Zip(sheets)
			.GroupBy(pair => pair.First.Source.Workbook.Path, pair => pair.Second.Records,
				StringComparer.OrdinalIgnoreCase)
			.Where(group => group.All(records => records == 0))
			.Select(group => group.Key)
			.ToHashSet(StringComparer.OrdinalIgnoreCase);

		var outputs = NameOutputs(request, chosen.Select(item => item.Source).ToList(),
			sheets.Select(sheet => sheet.Records != 0).ToList());
		var inputs = InputPaths(request.Recipe).ToHashSet(StringComparer.OrdinalIgnoreCase);
		var taken = ActiveOutputPaths();
		var writable = new Dictionary<string, bool>();

		var jobs = new List<CompiledWorksheet>(chosen.Count);
		foreach (var (((mapping, source), (records, problems)), output) in chosen.Zip(sheets).Zip(outputs))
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

			jobs.Add(new CompiledWorksheet(path, name, output, records, problems, warnings));
		}

		return jobs;
	}

	#region Reading

	/// <summary>Returns the data rows of each worksheet, <see langword="null" /> for one the workbook does not have.</summary>
	private async Task<Result<IReadOnlyDictionary<WorksheetIdentifier, int?>>> CountRowsAsync(
		WorkbookIdentifier identifier, IEnumerable<WorksheetIdentifier> worksheets, CancellationToken ct)
	{
		var opened = await workbooks.OpenWorkbookAsync(identifier, ct).ConfigureAwait(false);
		if (!opened.TryGet(out var workbook, out var problem)) return problem;

		using (workbook)
		{
			// The first row holds the headers.
			return worksheets.Distinct().ToDictionary(id => id,
				id => workbook.GetWorksheet(id) is { } sheet ? Math.Max(0, sheet.RowCount - 1) : (int?)null);
		}
	}

	private static async Task<(int? Records, List<Problem> Problems)> ReadSheetAsync(
		WorksheetSource source, Task<Result<IReadOnlyDictionary<WorksheetIdentifier, int?>>> book)
	{
		var path = source.Workbook.Path;
		var name = source.Worksheet.Name;
		var problems = new List<Problem>();
		int? records = null;

		if (!(await book.ConfigureAwait(false)).TryGet(out var rows, out var problem))
			problems.Add(problem);
		else if (rows[source.Worksheet] is not { } count)
			problems.Add(new WorksheetProblem.NotFound(path, name));
		else if (source.RowFilter is not { IsValid: false })
			records = source.RowFilter?.GetIndices(count).Count() ?? count;

		if (source.RowFilter is { IsValid: false })
			problems.Add(new WorksheetProblem.InvalidRowFilter(path, name));

		return (records, problems);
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
	///     Names the output of every worksheet. Among those that make a file, the first keeps a shared name and later
	///     ones get <c> (1)</c>, <c> (2)</c>; a numbered name never takes the name another output has by itself, nor
	///     that of a file already on disk.
	/// </summary>
	private List<string> NameOutputs(GenerationRequest request, IReadOnlyList<WorksheetSource> sources,
		IReadOnlyList<bool> makesFile)
	{
		var extension = $".{request.PresentationType.ToString().ToLowerInvariant()}";
		var outputs = sources.Select(source => Path.Combine(request.SaveFolder,
				Path.GetFileNameWithoutExtension(source.Workbook.Path),
				Naming.SanitizeFileName(source.Worksheet.Name) + extension))
			.ToList();
		var reserved = outputs.Where((_, i) => makesFile[i]).ToHashSet(StringComparer.OrdinalIgnoreCase);
		var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		for (var i = 0; i < outputs.Count; i++)
		{
			if (!makesFile[i] || used.Add(outputs[i])) continue;

			var stem = outputs[i][..^extension.Length];
			for (var number = 1;; number++)
			{
				var candidate = $"{stem} ({number}){extension}";
				if (!reserved.Add(candidate) || files.FileExists(candidate)) continue;

				outputs[i] = candidate;
				break;
			}
		}

		return outputs;
	}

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
	private HashSet<string> ActiveOutputPaths()
	{
		return runtime.All
			.OfType<GenerationRun>()
			.SelectMany(workflow => workflow.Jobs.OfType<WorksheetJob>())
			.Where(job => job.Status.CanStop)
			.Select(job => job.Output.OutputPath)
			.ToHashSet(StringComparer.OrdinalIgnoreCase);
	}

	#endregion
}
