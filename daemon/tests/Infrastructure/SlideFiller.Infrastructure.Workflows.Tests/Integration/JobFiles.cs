/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows.Tests
 * File: JobFiles.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.IO.Compression;
using System.Reflection;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Validation;
using FluentAssertions;
using Xunit;
using Microsoft.Extensions.DependencyInjection;
using SlideFiller.Application.Storage.Ports;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Domain.Generation.Recipes;
using Workbook = DocumentFormat.OpenXml.Spreadsheet.Workbook;
using Worksheet = DocumentFormat.OpenXml.Spreadsheet.Worksheet;
using WorksheetSource = SlideFiller.Domain.Generation.Recipes.WorksheetSource;

namespace SlideFiller.Infrastructure.Workflows.Tests.Integration;

/// <summary>A workbook, a template and an output of one job, in a folder of their own.</summary>
internal sealed partial class JobFiles : IDisposable
{
	public JobFiles()
	{
		Root = Directory.CreateTempSubdirectory("job-").FullName;
		Workbook = Path.Combine(Root, "Data.xlsx");
		Template = Path.Combine(Root, "Template.pptx");
		Output = Path.Combine(Root, "out", "result.pptx");
		File.Copy(Path.Combine("fixtures", "data", "Template.pptx"), Template);
		Records(12);
	}

	public string Root { get; }

	public string Workbook { get; }

	public string Template { get; }

	public string Output { get; }

	public void Dispose()
	{
		Directory.Delete(Root, true);
	}

	/// <summary>Writes the records <c>rec-1</c> to <c>rec-n</c>.</summary>
	public void Records(int count)
	{
		Records(Names(1, count));
	}

	/// <summary>Writes one record for each name, in the column <c>Provider</c>.</summary>
	public void Records(IEnumerable<string> names, string sheet = "Data", string? other = null)
	{
		using var document = SpreadsheetDocument.Create(Workbook, SpreadsheetDocumentType.Workbook);
		var workbook = document.AddWorkbookPart();
		var part = workbook.AddNewPart<WorksheetPart>();
		part.Worksheet = new Worksheet(new SheetData(names.Prepend("Provider").Select((name, index) =>
		{
			var row = new Row(Cell($"A{index + 1}", name)) { RowIndex = (uint)index + 1 };
			if (other is not null) row.Append(Cell($"B{index + 1}", index == 0 ? "Other" : other));
			return (OpenXmlElement)row;
		})));
		workbook.Workbook = new Workbook(new Sheets(new Sheet
			{ Id = workbook.GetIdOfPart(part), SheetId = 1, Name = sheet }));
	}

	/// <summary>Writes a worksheet with these cells, the first row being the headers. A text after <c>!</c> is an error of Excel.</summary>
	public void Cells(params string[][] rows)
	{
		using var document = SpreadsheetDocument.Create(Workbook, SpreadsheetDocumentType.Workbook);
		var workbook = document.AddWorkbookPart();
		var part = workbook.AddNewPart<WorksheetPart>();
		part.Worksheet = new Worksheet(new SheetData(rows.Select((cells, row) => (OpenXmlElement)new Row(
			cells.Select((text, column) => Cell($"{(char)('A' + column)}{row + 1}", text))) { RowIndex = (uint)row + 1 })));
		workbook.Workbook = new Workbook(new Sheets(new Sheet
			{ Id = workbook.GetIdOfPart(part), SheetId = 1, Name = "Data" }));
	}

	private static Cell Cell(string reference, string text)
	{
		if (text.StartsWith('!'))
			return new Cell { CellReference = reference, DataType = CellValues.Error, CellValue = new CellValue(text[1..]) };

		return new Cell
		{
			CellReference = reference,
			DataType = CellValues.InlineString,
			InlineString = new InlineString(new Text(text))
		};
	}

	public static List<string> Names(int first, int last)
	{
		return [.. Enumerable.Range(first, Math.Max(0, last - first + 1)).Select(n => $"rec-{n}")];
	}

	public PresentationPlan Plan(string? output = null, IReadOnlyList<ImageInstruction>? images = null,
		RowFilter? filter = null)
	{
		return new PresentationPlan(
			new WorksheetSource(new WorkbookIdentifier(Workbook), new WorksheetIdentifier("Data"), null, filter),
			new PresentationSource(new PresentationIdentifier(Template), new SlideIdentifier(1)),
			[new TextInstruction(new HashSet<string> { "Provider" }, [new ColumnIdentifier("Provider")])],
			images ?? [], output ?? Output, true) { WorkbookName = "book", Name = Path.GetFileNameWithoutExtension(output ?? Output) };
	}

	/// <summary>Replaces a text in every XML part of the template, and renames parts whose name holds it.</summary>
	public void EditTemplate(string from, string to)
	{
		using var archive = ZipFile.Open(Template, ZipArchiveMode.Update);
		foreach (var entry in archive.Entries.ToList())
		{
			if (!entry.FullName.EndsWith(".xml", StringComparison.Ordinal) &&
			    !entry.FullName.EndsWith(".rels", StringComparison.Ordinal))
				continue;

			string content;
			using (var reader = new StreamReader(entry.Open()))
			{
				content = reader.ReadToEnd();
			}

			var name = entry.FullName.Replace(from, to);
			entry.Delete();
			using var writer = new StreamWriter(archive.CreateEntry(name).Open());
			writer.Write(content.Replace(from, to));
		}
	}

	/// <summary>The record on each slide of a presentation, checked to be a valid one.</summary>
	public static async Task<List<string>> RecordsOn(WorkflowTestHarness harness, string path)
	{
		using (var document = PresentationDocument.Open(path, false))
		{
			new OpenXmlValidator(FileFormatVersions.Microsoft365).Validate(document, TestContext.Current.CancellationToken)
				.Select(error => error.Description).Should().BeEmpty();
		}

		var texts = await harness.TextsOfAsync(path, TestContext.Current.CancellationToken);
		return [.. texts.Select(text => RecordName().Match(text).Value)];
	}

	[System.Text.RegularExpressions.GeneratedRegex("(rec|new)-[0-9]+")]
	private static partial Regex RecordName();
}

/// <summary>What a process that dies throws: nothing in the job expects it.</summary>
internal sealed class CrashException() : Exception("The process died here.");

/// <summary>The real files, where a test keeps one from being created.</summary>
internal class FaultyFiles : DispatchProxy
{
	private IFileStore _real = null!;

	/// <summary>Runs before a file is created; throwing keeps it from being created.</summary>
	public Action<string>? Creating { get; set; }

	public static Action<IServiceCollection> Into(Action<FaultyFiles> set)
	{
		return services =>
		{
			var registered = services.Last(service => service.ServiceType == typeof(IFileStore));
			services.AddSingleton<IFileStore>(provider =>
			{
				var files = Create<IFileStore, FaultyFiles>();
				var faults = (FaultyFiles)(object)files;
				faults._real = (IFileStore)ActivatorUtilities.CreateInstance(provider, registered.ImplementationType!);
				set(faults);
				return files;
			});
		};
	}

	protected override object? Invoke(MethodInfo? method, object?[]? args)
	{
		if (method!.Name == nameof(IFileStore.CreateFile)) Creating?.Invoke((string)args![0]!);
		return method.Invoke(_real, BindingFlags.DoNotWrapExceptions, null, args, null);
	}
}
