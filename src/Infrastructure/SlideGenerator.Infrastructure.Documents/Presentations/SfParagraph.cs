/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents
 * File: SfParagraph.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SyncfusionParagraph = Syncfusion.Presentation.IParagraph;


using Paragraph = SlideGenerator.Domain.Documents.Presentations.Paragraph;
using TextPart = SlideGenerator.Domain.Documents.Presentations.TextPart;

namespace SlideGenerator.Infrastructure.Documents.Presentations;

internal class SfParagraph(SyncfusionParagraph core) : Paragraph
{
    internal readonly SyncfusionParagraph Core = core;
    public override IEnumerable<TextPart> TextParts => Core.TextParts.Select(tp => new SfTextPart(tp));
    public override int TextPartsCount => Core.TextParts.Count;

    public override TextPart AddTextPart(TextPart textPart)
    {
        var coreTextPart = Core.AddTextPart(textPart.Text);

        if (textPart is SfTextPart sfTextPart)
        {
            var sourceFont = sfTextPart.Core.Font;
            var targetFont = coreTextPart.Font;

            targetFont.CapsType = sourceFont.CapsType;
            targetFont.Color = sourceFont.Color;
            targetFont.Bold = sourceFont.Bold;
            targetFont.Italic = sourceFont.Italic;
            targetFont.Subscript = sourceFont.Subscript;
            targetFont.Superscript = sourceFont.Superscript;
            targetFont.FontName = sourceFont.FontName;
            targetFont.FontSize = sourceFont.FontSize;
            targetFont.StrikeType = sourceFont.StrikeType;
            targetFont.Underline = sourceFont.Underline;
            targetFont.LanguageID = sourceFont.LanguageID;
            if (sourceFont.HighlightColor.A != 0)
                targetFont.HighlightColor = sourceFont.HighlightColor;
        }

        return new SfTextPart(coreTextPart);
    }

    public override void RemoveAt(int index)
    {
        Core.TextParts.RemoveAt(index);
    }
}
