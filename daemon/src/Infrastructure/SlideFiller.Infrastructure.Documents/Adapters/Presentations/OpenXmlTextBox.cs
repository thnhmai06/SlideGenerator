/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents
 * File: OpenXmlTextBox.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using DocumentFormat.OpenXml;
using SlideFiller.Domain.Documents.Presentations;
using A = DocumentFormat.OpenXml.Drawing;

namespace SlideFiller.Infrastructure.Documents.Adapters.Presentations;

/// <summary>An element that holds paragraphs, whatever it is called where it stands.</summary>
/// <param name="core">The element.</param>
internal sealed class OpenXmlTextBox(OpenXmlElement core) : TextBox
{
	private A.Paragraph? _filler;

	public override string DisplayText => string.Join('\r', CoreParagraphs.Select(paragraph =>
		string.Concat(paragraph.ChildElements.Where(OpenXmlTextPart.IsTextPart).Select(OpenXmlTextPart.TextOf))));

	public override IEnumerable<Paragraph> Paragraphs =>
		CoreParagraphs.Select(paragraph => new OpenXmlParagraph(paragraph));

	public override int ParagraphCount => CoreParagraphs.Count();

	private IEnumerable<A.Paragraph> CoreParagraphs => core.Elements<A.Paragraph>();

	/// <summary>Finds the text boxes anywhere below an element.</summary>
	public static IEnumerable<OpenXmlTextBox> In(OpenXmlElement? root)
	{
		return (root?.Descendants<A.Paragraph>() ?? []).Select(paragraph => paragraph.Parent!).Distinct()
			.Select(parent => new OpenXmlTextBox(parent));
	}

	public override Paragraph AddParagraph(Paragraph source)
	{
		var paragraph = Emptied(((OpenXmlParagraph)source).Core);
		core.Append(paragraph);
		_filler?.Remove();
		_filler = null;
		return new OpenXmlParagraph(paragraph);
	}

	/// <summary>Removes every paragraph. The file format wants at least one, so an empty one stays until the next is added.</summary>
	public override void ClearParagraph()
	{
		if (CoreParagraphs.FirstOrDefault() is not { } first) return;

		_filler = Emptied(first);
		// An empty paragraph is as high as its end mark, which without a format is 18 pt and stretches the row of a table.
		if (_filler.GetFirstChild<A.EndParagraphRunProperties>() is null &&
		    first.Descendants<A.RunProperties>().FirstOrDefault() is { } format)
		{
			var end = new A.EndParagraphRunProperties(format.ChildElements.Select(child => child.CloneNode(true)));
			end.SetAttributes(format.GetAttributes());
			_filler.Append(end);
		}

		core.RemoveAllChildren<A.Paragraph>();
		core.Append(_filler);
	}

	private static A.Paragraph Emptied(A.Paragraph source)
	{
		var paragraph = (A.Paragraph)source.CloneNode(true);
		foreach (var part in paragraph.ChildElements.Where(OpenXmlTextPart.IsTextPart).ToList()) part.Remove();
		return paragraph;
	}
}
