/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents.Tests
 * File: TextBoxTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using FluentAssertions;
using SlideFiller.Application.Generation.Logic;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Infrastructure.Documents.Services;
using Xunit;
using C = DocumentFormat.OpenXml.Drawing.Charts;
using Dgm = DocumentFormat.OpenXml.Drawing.Diagrams;
using Dsp = DocumentFormat.OpenXml.Office.Drawing;

namespace SlideFiller.Infrastructure.Documents.Tests.Integration;

/// <summary>Every place of a slide that a user can type into is found and filled, on each copy apart.</summary>
[Trait("Category", "Integration")]
public sealed class TextBoxTests : IDisposable
{
	private const string A = "xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\"";
	private const string Uri = "http://schemas.openxmlformats.org/drawingml/2006/";
	private readonly string _folder = Directory.CreateTempSubdirectory("sg-boxes-").FullName;
	private readonly MustacheEngine _engine = new();
	private readonly OpenXmlPresentationService _service;

	/// <summary>Creates the service under test.</summary>
	public TextBoxTests()
	{
		_service = new OpenXmlPresentationService(_engine);
	}

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	/// <inheritdoc />
	public void Dispose()
	{
		Directory.Delete(_folder, true);
	}

	/// <summary>The placeholders of a table, a chart, a SmartArt graphic and a shape in a group are all offered.</summary>
	[Fact]
	public async Task SummarizePresentationAsync_TextInEveryPlace_ListsAllPlaceholders()
	{
		var summary = (await _service.SummarizePresentationAsync(new PresentationIdentifier(Template()), Ct)).Require();

		summary.Slides[1].Placeholders.Should().Contain(["cell", "title", "axis", "drawn", "smart"]);
	}

	/// <summary>Each copy holds its own texts everywhere, also after its slide was let go from memory.</summary>
	[Fact]
	public async Task Compose_TextInEveryPlace_FillsEachCopyApart()
	{
		var template = Template();
		var output = Path.Combine(_folder, "output.pptx");
		File.Copy(template, output);
		var composer = new TextComposer(_engine);
		using (var source = (await _service.OpenPresentationReadOnlyAsync(new PresentationIdentifier(template), Ct))
		       .Require())
		using (var made = (await _service.OpenPresentationAsync(new PresentationIdentifier(output), Ct)).Require())
		{
			while (made.SlideCount > 0) made.RemoveSlideAt(made.SlideCount - 1);
			for (var i = 1; i <= 3; i++)
			{
				var slide = made.AddSlide(source.Slides.ElementAt(1));
				var values = new[] { "cell", "title", "axis", "drawn", "smart" }
					.ToDictionary(name => name, name => $"{name}-{i}");
				foreach (var box in slide.TextBoxes) composer.Compose(box, values);
				if (i == 2) made.Save();
			}

			made.Save();
		}

		using var file = PresentationDocument.Open(output, false);
		var slides = CommentedTemplate.Slides(file).Select(slide => slide.Part).ToList();
		slides.Should().HaveCount(3);
		for (var i = 1; i <= 3; i++)
		{
			var slide = slides[i - 1];
			var chart = slide.ChartParts.Single();
			slide.Slide!.InnerText.Should().Contain($"Cell cell-{i}");
			chart.ChartSpace!.InnerText.Should().Contain($"Chart title-{i}").And.Contain($"Axis axis-{i}");
			chart.ChartDrawingPart!.UserShapes!.InnerText.Should().Contain($"Drawn drawn-{i}");
			slide.DiagramDataParts.Single().DataModelRoot!.InnerText.Should().Be($"Smart smart-{i}");
			slide.GetPartsOfType<DiagramPersistLayoutPart>().Single().Drawing!.InnerText.Should().Be($"Smart smart-{i}");
			slide.Slide.InnerText.Should().NotContain("{{cell}}");
		}

		Errors(file).Except(Errors(template)).Should().BeEmpty();
	}

	// The second slide of Layouts.pptx has a table and a chart; the texts are added the way PowerPoint writes them.
	private string Template()
	{
		var path = Path.Combine(_folder, $"template-{Guid.NewGuid():N}.pptx");
		File.Copy(Path.Combine("fixtures", "data", "Layouts.pptx"), path);
		using var file = PresentationDocument.Open(path, true);
		var slide = CommentedTemplate.Slides(file)[1].Part;

		slide.Slide!.Descendants<DocumentFormat.OpenXml.Drawing.TableCell>().First().TextBody =
			new DocumentFormat.OpenXml.Drawing.TextBody($"<a:txBody {A}><a:bodyPr/><a:lstStyle/>{Text("Cell {{cell}}")}</a:txBody>");

		var chart = slide.ChartParts.Single();
		var root = chart.ChartSpace!.GetFirstChild<C.Chart>()!;
		root.Title = Title("Chart {{title}}");
		root.AutoTitleDeleted = new C.AutoTitleDeleted { Val = false };
		var axis = root.PlotArea!.GetFirstChild<C.ValueAxis>()!;
		axis.Title = Title("Axis {{axis}}");
		var drawing = chart.AddNewPart<ChartDrawingPart>();
		drawing.UserShapes = new C.UserShapes(
			$"<c:userShapes xmlns:c=\"{Uri}chart\" {A} xmlns:cdr=\"{Uri}chartDrawing\"><cdr:relSizeAnchor>" +
			"<cdr:from><cdr:x>0.1</cdr:x><cdr:y>0.1</cdr:y></cdr:from><cdr:to><cdr:x>0.5</cdr:x><cdr:y>0.5</cdr:y></cdr:to>" +
			"<cdr:sp><cdr:nvSpPr><cdr:cNvPr id=\"2\" name=\"T\"/><cdr:cNvSpPr txBox=\"1\"/></cdr:nvSpPr><cdr:spPr/>" +
			$"<cdr:txBody><a:bodyPr/><a:lstStyle/>{Text("Drawn {{drawn}}")}</cdr:txBody></cdr:sp></cdr:relSizeAnchor></c:userShapes>");
		chart.ChartSpace.Append(new C.UserShapesReference { Id = chart.GetIdOfPart(drawing) });

		slide.AddNewPart<DiagramDataPart>().DataModelRoot = new Dgm.DataModelRoot(
			$"<dgm:dataModel xmlns:dgm=\"{Uri}diagram\" {A}><dgm:ptLst><dgm:pt modelId=\"1\"><dgm:prSet/><dgm:spPr/>" +
			$"<dgm:t><a:bodyPr/><a:lstStyle/>{Text("Smart {{smart}}")}</dgm:t></dgm:pt></dgm:ptLst><dgm:bg/><dgm:whole/></dgm:dataModel>");
		slide.AddNewPart<DiagramPersistLayoutPart>().Drawing = new Dsp.Drawing(
			$"<dsp:drawing xmlns:dsp=\"http://schemas.microsoft.com/office/drawing/2008/diagram\" {A}><dsp:spTree>" +
			"<dsp:nvGrpSpPr><dsp:cNvPr id=\"0\" name=\"\"/><dsp:cNvGrpSpPr/></dsp:nvGrpSpPr><dsp:grpSpPr/>" +
			"<dsp:sp modelId=\"{11111111-1111-1111-1111-111111111111}\"><dsp:nvSpPr><dsp:cNvPr id=\"0\" name=\"\"/><dsp:cNvSpPr/>" +
			$"</dsp:nvSpPr><dsp:spPr/><dsp:txBody><a:bodyPr/><a:lstStyle/>{Text("Smart {{smart}}")}</dsp:txBody></dsp:sp></dsp:spTree></dsp:drawing>");
		file.Save();
		return path;
	}

	private static C.Title Title(string text)
	{
		return new C.Title($"<c:title xmlns:c=\"{Uri}chart\" {A}><c:tx><c:rich><a:bodyPr/><a:lstStyle/>{Text(text)}" +
		                   "</c:rich></c:tx><c:overlay val=\"0\"/></c:title>");
	}

	private static string Text(string text)
	{
		return $"<a:p><a:r><a:rPr lang=\"en-US\" sz=\"1200\"/><a:t>{text}</a:t></a:r></a:p>";
	}

	private static List<string> Errors(string path)
	{
		using var file = PresentationDocument.Open(path, false);
		return Errors(file);
	}

	private static List<string> Errors(PresentationDocument file)
	{
		return new OpenXmlValidator(FileFormatVersions.Microsoft365).Validate(file, Ct)
			.Select(error => $"{error.Part?.GetType().Name} {error.Description}").ToList();
	}
}
