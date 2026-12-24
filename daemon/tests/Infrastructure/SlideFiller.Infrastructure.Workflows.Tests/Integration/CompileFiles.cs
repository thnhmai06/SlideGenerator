/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows.Tests
 * File: CompileFiles.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Recipes;
using Workbook = DocumentFormat.OpenXml.Spreadsheet.Workbook;
using Worksheet = DocumentFormat.OpenXml.Spreadsheet.Worksheet;
using WorksheetSource = SlideFiller.Domain.Generation.Recipes.WorksheetSource;

namespace SlideFiller.Infrastructure.Workflows.Tests.Integration;

/// <summary>Small real files in a folder of their own, and requests that read them.</summary>
internal sealed class CompileFiles : IDisposable
{
	public CompileFiles()
	{
		Root = Directory.CreateTempSubdirectory("compile-").FullName;
		Template = Copy("Template.pptx");
		Output = Path.Combine(Root, "out");
	}

	public string Root { get; }

	/// <summary>A template whose first slide has the placeholder <c>Provider</c>.</summary>
	public string Template { get; }

	public string Output { get; }

	public void Dispose()
	{
		Directory.Delete(Root, true);
	}

	public string Copy(string fixture, string? name = null)
	{
		var path = Path.Combine(Root, name ?? Path.GetFileName(fixture));
		File.Copy(Path.Combine("fixtures", "data", fixture), path);
		return path;
	}

	public string Write(string name, string content)
	{
		var path = Path.Combine(Root, name);
		File.WriteAllText(path, content);
		return path;
	}

	/// <summary>Writes a workbook with one column <c>Provider</c> and, per sheet, the given number of records.</summary>
	public string Workbook(string name, params (string Sheet, int Records)[] sheets)
	{
		var path = Path.Combine(Root, name);
		using var document = SpreadsheetDocument.Create(path, SpreadsheetDocumentType.Workbook);
		var workbook = document.AddWorkbookPart();
		var list = new Sheets();
		var id = 1U;
		foreach (var (sheet, records) in sheets)
		{
			var part = workbook.AddNewPart<WorksheetPart>();
			part.Worksheet = new Worksheet(new SheetData(Enumerable.Range(1, records + 1).Select(row =>
				(OpenXmlElement)new Row(new Cell
				{
					CellReference = $"A{row}",
					DataType = CellValues.InlineString,
					InlineString = new InlineString(new Text(row == 1 ? "Provider" : $"P{row}"))
				}) { RowIndex = (uint)row })));
			list.Append(new Sheet { Id = workbook.GetIdOfPart(part), SheetId = id++, Name = sheet });
		}

		workbook.Workbook = new Workbook(list);
		return path;
	}

	public static WorksheetSource Source(string workbook, string sheet, RowFilter? filter = null,
		string? password = null)
	{
		return new WorksheetSource(new WorkbookIdentifier(workbook, password), new WorksheetIdentifier(sheet), null,
			filter);
	}

	public Mapping Map(params WorksheetSource[] sources)
	{
		return Map(Template, 1, sources);
	}

	public static Mapping Map(string template, int slide, params WorksheetSource[] sources)
	{
		return new Mapping(sources,
			new PresentationSource(new PresentationIdentifier(template), new SlideIdentifier(slide)),
			[new TextInstruction(new HashSet<string> { "Provider" }, [new ColumnIdentifier("Provider")])], []);
	}

	public GenerationRequest Request(params Mapping[] mappings)
	{
		return new GenerationRequest("run", Output, OutputType.Pptx, false, false, new Recipe(mappings));
	}
}
