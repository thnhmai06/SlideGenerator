/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents.Tests
 * File: ParagraphFormatIntegrationTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideGenerator.Application.Generation.Logic;
using SlideGenerator.Infrastructure.Documents.Adapters.Presentations;
using SlideGenerator.Infrastructure.Documents.Services;
using Xunit;
using P = DocumentFormat.OpenXml.Presentation;

namespace SlideGenerator.Infrastructure.Documents.Tests.Integration;

/// <summary>Filling a text box keeps how the template formats its paragraphs and runs.</summary>
[Trait("Category", "Integration")]
public sealed class ParagraphFormatIntegrationTests
{
	private const string Format =
		"<a:pPr marL=\"508000\" lvl=\"2\" indent=\"-254000\" algn=\"ctr\"><a:spcBef><a:spcPts val=\"600\"/></a:spcBef>" +
		"<a:spcAft><a:spcPts val=\"800\"/></a:spcAft><a:buChar char=\"*\"/></a:pPr>";

	/// <summary>Alignment, level, spacing and list format of a paragraph are the template's.</summary>
	[Fact]
	public void Compose_FormattedParagraph_KeepsItsFormat()
	{
		Fill($"<a:p>{Format}<a:r><a:t>Name: {{{{name}}}}</a:t></a:r><a:endParaRPr sz=\"900\"/></a:p>")
			.Should().Be(
				$"<a:p>{Format}<a:r><a:t>Name: </a:t></a:r><a:r><a:t>Alice</a:t></a:r><a:endParaRPr sz=\"900\"/></a:p>");
	}

	/// <summary>The text that replaces a placeholder keeps every format of its run, including the ones we do not know.</summary>
	[Fact]
	public void Compose_FormattedRun_KeepsItsFormat()
	{
		const string run = "<a:rPr lang=\"vi-VN\" b=\"1\" spc=\"300\" baseline=\"30000\"><a:solidFill><a:srgbClr val=\"FF0000\"/>" +
		                   "</a:solidFill><a:latin typeface=\"Arial\"/></a:rPr>";

		Fill($"<a:p><a:r>{run}<a:t>{{{{name}}}}</a:t></a:r></a:p>")
			.Should().Be($"<a:p><a:r>{run}<a:t>Alice</a:t></a:r></a:p>");
	}

	/// <summary>Every paragraph a section repeats is formatted like the one it repeats.</summary>
	[Fact]
	public void Compose_RepeatedParagraph_EachCopyKeepsItsFormat()
	{
		Fill("<a:p><a:r><a:t>{{#items}}</a:t></a:r></a:p>" +
		     "<a:p><a:pPr algn=\"r\"/><a:r><a:t>{{.}}</a:t></a:r></a:p>" +
		     "<a:p><a:r><a:t>{{/items}}</a:t></a:r></a:p>")
			.Should().Be("<a:p><a:pPr algn=\"r\"/><a:r><a:t>a</a:t></a:r></a:p>" +
			             "<a:p><a:pPr algn=\"r\"/><a:r><a:t>b</a:t></a:r></a:p>");
	}

	/// <summary>A line break inside a paragraph stays where the template has it.</summary>
	[Fact]
	public void Compose_LineBreakInParagraph_IsKept()
	{
		Fill("<a:p><a:r><a:t>Name:</a:t></a:r><a:br/><a:r><a:t>{{name}}</a:t></a:r></a:p>")
			.Should().Be("<a:p><a:r><a:t>Name:</a:t></a:r><a:br/><a:r><a:t>Alice</a:t></a:r></a:p>");
	}

	/// <summary>A slide number next to a placeholder stays a field, so it keeps counting.</summary>
	[Fact]
	public void Compose_FieldInParagraph_StaysAField()
	{
		const string field = "<a:fld id=\"{B6F15528-21DE-4FAA-801E-634DDDAF4B2B}\" type=\"slidenum\"><a:t>1</a:t></a:fld>";

		Fill($"<a:p><a:r><a:t>{{{{name}}}}</a:t></a:r>{field}</a:p>")
			.Should().Be($"<a:p><a:r><a:t>Alice</a:t></a:r>{field}</a:p>");
	}

	/// <summary>A value of several lines becomes line breaks, and control characters that XML cannot hold are dropped.</summary>
	[Fact]
	public void Compose_ValueOfSeveralLines_BreaksTheLine()
	{
		Fill("<a:p><a:r><a:rPr b=\"1\"/><a:t>{{lines}}</a:t></a:r></a:p>")
			.Should().Be("<a:p><a:r><a:rPr b=\"1\"/><a:t>one</a:t></a:r><a:br><a:rPr b=\"1\"/></a:br>" +
			             "<a:r><a:rPr b=\"1\"/><a:t>two 😀</a:t></a:r></a:p>");
	}

	/// <summary>A text box whose every paragraph disappears keeps an empty one: PowerPoint refuses a box without any.</summary>
	[Fact]
	public void Compose_NothingLeft_KeepsAnEmptyParagraph()
	{
		Fill("<a:p><a:r><a:t>{{blank}}</a:t></a:r></a:p>").Should().Be("<a:p/>");
	}

	private static string Fill(string paragraphs)
	{
		const string namespaces = "xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\"";
		var shape = new P.Shape(
			$"<p:sp xmlns:p=\"http://schemas.openxmlformats.org/presentationml/2006/main\" {namespaces}>" +
			$"<p:txBody><a:bodyPr/>{paragraphs}</p:txBody></p:sp>");

		new TextComposer(new MustacheEngine()).Compose(new OpenXmlShape(shape, null!),
			new Dictionary<string, string>
				{ ["name"] = "Alice", ["items"] = "a,b", ["lines"] = "one\r\ntwo\u0001 😀", ["blank"] = "" });

		return string.Concat(shape.TextBody!.Elements<DocumentFormat.OpenXml.Drawing.Paragraph>().Select(p => p.OuterXml))
			.Replace($" {namespaces}", "").Replace(" />", "/>");
	}
}
