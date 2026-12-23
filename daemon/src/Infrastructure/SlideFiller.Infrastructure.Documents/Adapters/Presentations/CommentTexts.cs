/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents
 * File: CommentTexts.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using A = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;
using P188 = DocumentFormat.OpenXml.Office2021.PowerPoint.Comment;

namespace SlideFiller.Infrastructure.Documents.Adapters.Presentations;

/// <summary>Reads and replaces the texts of the comments of a slide, replies included.</summary>
internal static class CommentTexts
{
	// Keeps the paragraphs of a comment apart while it is rendered as one text, so that a section can span them.
	private const char ParagraphEnd = '\u2029';

	/// <summary>Gets the text of each comment and reply.</summary>
	public static IEnumerable<string> Of(SlidePart slide)
	{
		return Plain(slide).Select(text => text.Text).Concat(Bodies(slide).Select(Join));
	}

	/// <summary>Replaces each text that <paramref name="fill" /> changes; the others keep their formatting.</summary>
	public static void Fill(SlidePart slide, Func<string, string> fill)
	{
		foreach (var text in Plain(slide))
		{
			var filled = fill(text.Text);
			if (filled != text.Text) text.Text = OpenXmlTextPart.Clean(filled);
		}

		foreach (var body in Bodies(slide))
		{
			var joined = Join(body);
			var filled = fill(joined);
			if (filled != joined) Write(body, filled.Split(ParagraphEnd));
		}
	}

	private static List<P.Text> Plain(SlidePart slide)
	{
		return slide.SlideCommentsPart?.CommentList?.Descendants<P.Text>().ToList() ?? [];
	}

	private static List<P188.TextBodyType> Bodies(SlidePart slide)
	{
		return slide.GetPartsOfType<PowerPointCommentPart>()
			.SelectMany(part => part.CommentList?.Descendants<P188.TextBodyType>() ?? [])
			.ToList();
	}

	private static string Join(OpenXmlElement body)
	{
		return string.Join(ParagraphEnd, body.Elements<A.Paragraph>().Select(paragraph =>
			string.Concat(paragraph.ChildElements.Where(OpenXmlTextPart.IsTextPart).Select(OpenXmlTextPart.TextOf))));
	}

	private static void Write(OpenXmlElement body, string[] lines)
	{
		var paragraphs = body.Elements<A.Paragraph>().ToList();
		// A section can repeat or drop paragraphs.
		while (paragraphs.Count < lines.Length)
		{
			var added = (A.Paragraph)paragraphs[^1].CloneNode(true);
			paragraphs[^1].InsertAfterSelf(added);
			paragraphs.Add(added);
		}

		foreach (var extra in paragraphs.Skip(lines.Length)) extra.Remove();

		foreach (var (paragraph, line) in paragraphs.Zip(lines))
		{
			var parts = paragraph.ChildElements.Where(OpenXmlTextPart.IsTextPart).ToList();
			if (parts.Count == 0) continue;

			foreach (var part in parts.Skip(1)) part.Remove();
			new OpenXmlTextPart(parts[0]).Text = line;
		}
	}
}
