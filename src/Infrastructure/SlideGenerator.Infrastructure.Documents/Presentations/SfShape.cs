/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Document
 * File: Shape.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;

using Syncfusion.Presentation;

using IShape = SlideGenerator.Application.Documents.Presentations.IShape;
using IParagraph = SlideGenerator.Application.Documents.Presentations.IParagraph;
using SlideGenerator.Application.Documents.Presentations;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Infrastructure.Documents;

namespace SlideGenerator.Infrastructure.Documents.Presentations;

internal sealed class SfShape(Syncfusion.Presentation.IShape core) : IShape
{
    // Syncfusion's IShape.Left/Top/Width/Height are points (1 pt = 1/72 in), not EMU — verified by
    // comparing a shape's reported Left against its raw OOXML <a:off>/<a:chOff> EMU value (EMU / 12700 =
    // points). Convert points → pixels at 96 DPI (1 in = 96 px), the unit IReadOnlyShape.Bounds documents.
    private const float PixelsPerPoint = 96.0f / 72.0f;

    public string Name => core.ShapeName;
    public ShapeIdentifier Identifier => new(Name);
    public string DisplayText => core.TextBody?.Text ?? string.Empty;

    public RectangleF Bounds => new(
        (float)core.Left * PixelsPerPoint,
        (float)core.Top * PixelsPerPoint,
        (float)core.Width * PixelsPerPoint,
        (float)core.Height * PixelsPerPoint);

    public IEnumerable<IParagraph> Paragraph =>
        core.TextBody.Paragraphs.Select(paragraph => new SfParagraph(paragraph));

    public int ParagraphsCount => core.TextBody.Paragraphs.Count;

    public byte[]? ImageData
    {
        get => GetOrSetImageData();
        set => GetOrSetImageData(value);
    }

    public IParagraph AddParagraph()
    {
        var coreParagraph = core.TextBody.AddParagraph();
        return new SfParagraph(coreParagraph);
    }

    public void ClearParagraph()
    {
        core.TextBody.Paragraphs.Clear();
    }

    private byte[]? GetOrSetImageData(byte[]? imageBytes = null)
    {
        // Picture
        if (core is IPicture picture)
        {
            if (imageBytes != null)
                picture.ImageData = imageBytes;
            return picture.ImageData;
        }

        // BlipFill
        if (core.Fill.FillType == FillType.Picture)
        {
            if (imageBytes != null)
                core.Fill.PictureFill.ImageBytes = imageBytes;
            return core.Fill.PictureFill.ImageBytes;
        }

        return null;
    }
}
