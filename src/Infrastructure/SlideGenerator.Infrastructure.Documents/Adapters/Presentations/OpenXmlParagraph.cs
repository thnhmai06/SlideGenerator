/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents
 * File: OpenXmlParagraph.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Domain.Documents.Presentations;
using A = DocumentFormat.OpenXml.Drawing;

namespace SlideGenerator.Infrastructure.Documents.Adapters.Presentations;

internal sealed class OpenXmlParagraph(A.Paragraph core) : Paragraph
{
	internal A.Paragraph Core { get; } = core;

	public override IEnumerable<TextPart> TextParts =>
		Core.ChildElements.Where(OpenXmlTextPart.IsTextPart).Select(element => new OpenXmlTextPart(element));

	public override int TextPartCount => Core.ChildElements.Count(OpenXmlTextPart.IsTextPart);

	public override TextPart AddTextPart(TextPart textPart)
	{
		var element = ((OpenXmlTextPart)textPart).Core.CloneNode(true);
		if (Core.GetFirstChild<A.EndParagraphRunProperties>() is { } end) Core.InsertBefore(element, end);
		else Core.Append(element);
		return new OpenXmlTextPart(element);
	}

	public override void RemoveAt(int index)
	{
		Core.ChildElements.Where(OpenXmlTextPart.IsTextPart).ElementAt(index).Remove();
	}
}
