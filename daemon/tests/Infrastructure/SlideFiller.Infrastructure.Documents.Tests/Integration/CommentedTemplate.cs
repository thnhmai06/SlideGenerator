/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents.Tests
 * File: CommentedTemplate.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using P = DocumentFormat.OpenXml.Presentation;
using A = DocumentFormat.OpenXml.Drawing;
using A16 = DocumentFormat.OpenXml.Office2016.Drawing;
using P14 = DocumentFormat.OpenXml.Office2010.PowerPoint;
using P15 = DocumentFormat.OpenXml.Office2013.PowerPoint;
using P188 = DocumentFormat.OpenXml.Office2021.PowerPoint.Comment;

namespace SlideFiller.Infrastructure.Documents.Tests.Integration;

/// <summary>Puts comments on the first slide of a presentation, written the way PowerPoint writes them.</summary>
internal static class CommentedTemplate
{
	private const string Author = "{11111111-1111-1111-1111-111111111111}";

	/// <summary>A classic comment by one author and a reply to it.</summary>
	public static void AddClassic(PresentationDocument file)
	{
		var authors = file.PresentationPart!.AddNewPart<CommentAuthorsPart>();
		authors.CommentAuthorList = new P.CommentAuthorList(new P.CommentAuthor
			{ Id = 0U, Name = "An", Initials = "A", LastIndex = 2U, ColorIndex = 0U });

		var slide = FirstSlide(file);
		var reply = Classic(2U, "Reply about {{name}} and {{{unbound}}}", 20);
		reply.Append(new P.CommentExtensionList(new P.CommentExtension(
				new P15.ThreadingInfo(new P15.ParentCommentIdentifier { AuthorId = 0U, Index = 1U })
					{ TimeZoneBias = 0 })
			{ Uri = "{C676402C-5697-4E1C-873F-D02D1690AC5C}" }));
		slide.AddNewPart<SlideCommentsPart>().CommentList =
			new P.CommentList(Classic(1U, "Check {{name}}, keep {{unbound}}", 10), reply);
	}

	/// <summary>A threaded comment on the slide with a reply, and a second one on a shape.</summary>
	public static void AddModern(PresentationDocument file)
	{
		var presentation = file.PresentationPart!;
		presentation.AddNewPart<PowerPointAuthorsPart>().AuthorList = new P188.AuthorList(new P188.Author
			{ Id = Author, Name = "An", Initials = "A", UserId = "An", ProviderId = "None" });

		var slide = FirstSlide(file);
		var slideId = presentation.Presentation!.SlideIdList!.GetFirstChild<P.SlideId>()!.Id!.Value;
		var part = slide.AddNewPart<PowerPointCommentPart>("rIdThreads");

		var shape = slide.Slide!.CommonSlideData!.ShapeTree!.Descendants<P.NonVisualDrawingProperties>().Skip(1)
			.First();
		// PowerPoint gives nearly every shape an id of the same local name as that of the slide.
		var shapeId = NewId();
		shape.Append(new A.NonVisualDrawingPropertiesExtensionList(
			new A.NonVisualDrawingPropertiesExtension(new A16.CreationId { Id = shapeId })
				{ Uri = "{FF2B5EF4-FFF2-40B4-BE49-F238E27FC236}" }));
		var sldMk = $"""<pc:docMk/><pc:sldMk cId="4242" sldId="{slideId}"/>""";
		part.CommentList = new P188.CommentList($"""
			<p188:cmLst xmlns:p188="http://schemas.microsoft.com/office/powerpoint/2018/8/main"
				xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main"
				xmlns:pc="http://schemas.microsoft.com/office/powerpoint/2013/main/command"
				xmlns:ac="http://schemas.microsoft.com/office/drawing/2013/main/command">
				<p188:cm id="{NewId()}" authorId="{Author}" created="2026-01-02T03:04:05.000">
					<pc:sldMkLst>{sldMk}</pc:sldMkLst>
					<p188:replyLst>
						<p188:reply id="{NewId()}" authorId="{Author}" created="2026-01-02T03:05:05.000">
							{Body("Reply about {{name}} and {{{unbound}}}")}
						</p188:reply>
					</p188:replyLst>
					{Body("Check {{name}},", "keep {{unbound}}")}
				</p188:cm>
				<p188:cm id="{NewId()}" authorId="{Author}" created="2026-01-02T03:06:05.000">
					<ac:deMkLst>{sldMk}<ac:spMk id="{shape.Id}" creationId="{shapeId}"/></ac:deMkLst>
					{Body("No placeholder here")}
				</p188:cm>
			</p188:cmLst>
			""");

		var root = slide.Slide;
		var extensions = root.GetFirstChild<P.SlideExtensionList>() ?? root.AppendChild(new P.SlideExtensionList());
		extensions.Append(new P.SlideExtension(new P188.CommentRelationship { Id = "rIdThreads" })
			{ Uri = "{6950BFC3-D8DA-4A85-94F7-54DA5524770B}" });
		root.CommonSlideData.Append(new P.CommonSlideDataExtensionList(
			new P.CommonSlideDataExtension(new P14.CreationId { Val = 4242U })
				{ Uri = "{BB962C8B-B14F-4D97-AF65-F5344CB8AC3E}" }));
	}

	/// <summary>The slides of a presentation in order.</summary>
	public static List<(uint Id, SlidePart Part)> Slides(PresentationDocument file)
	{
		return file.PresentationPart!.Presentation!.SlideIdList!.Elements<P.SlideId>()
			.Select(id => (id.Id!.Value, (SlidePart)file.PresentationPart.GetPartById(id.RelationshipId!)))
			.ToList();
	}

	private static SlidePart FirstSlide(PresentationDocument file)
	{
		return Slides(file)[0].Part;
	}

	private static P.Comment Classic(uint index, string text, long position)
	{
		return new P.Comment(new P.Position { X = position, Y = position }, new P.Text(text))
			{ AuthorId = 0U, DateTime = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc), Index = index };
	}

	private static string Body(params string[] lines)
	{
		var paragraphs = string.Concat(lines.Select(line => $"""<a:p><a:r><a:rPr lang="en-US"/><a:t>{line}</a:t></a:r></a:p>"""));
		return $"<p188:txBody><a:bodyPr/><a:lstStyle/>{paragraphs}</p188:txBody>";
	}

	private static string NewId()
	{
		return Guid.NewGuid().ToString("B").ToUpperInvariant();
	}
}
