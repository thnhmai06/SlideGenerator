/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents
 * File: SfSlide.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;
using System.Security.Cryptography;
using System.Text;

using Syncfusion.Presentation;
using Syncfusion.PresentationRenderer;

using SlideGenerator.Domain.Documents.Presentations;

using Presentation = SlideGenerator.Domain.Documents.Presentations.Presentation;
using Shape = SlideGenerator.Domain.Documents.Presentations.Shape;
using Slide = SlideGenerator.Domain.Documents.Presentations.Slide;

namespace SlideGenerator.Infrastructure.Documents.Presentations;

internal sealed class SfSlide(Syncfusion.Presentation.ISlide core) : Slide
{
    // Same conversion as SfShape.PixelsPerPoint (Shape.cs) — Syncfusion's ISlideSize.Width/Height are points,
    // verified against the Syncfusion.Presentation.NET 34.2.3 XML doc ("Gets the width, in points. Read-only.").
    // ISlideSize is exposed via IBaseSlide (inherited by Slide), not Presentation itself — every slide in a
    // deck reports the same size (OOXML has one presentation-wide <p:sldSz>), so reading it off any one slide
    // is equivalent to a presentation-level property.
    private const float PixelsPerPoint = 96.0f / 72.0f;

    internal Syncfusion.Presentation.ISlide Core { get; } = core;

    public override IEnumerable<Shape> Shapes => FlattenShapes(Core.Shapes);

    public override SizeF SlideSize => new(
        (float)Core.SlideSize.Width * PixelsPerPoint,
        (float)Core.SlideSize.Height * PixelsPerPoint);

    /// <summary>
    ///     Recursively walks <paramref name="items" />, descending into every <see cref="IGroupShape" /> so
    ///     grouped shapes are visible by <see cref="ShapeIdentifier" /> like any top-level shape — a shape
    ///     placed inside a PowerPoint group (a common authoring pattern, e.g. an image + caption) would
    ///     otherwise never be matched by <c>TextInstruction</c>/<c>ImageInstruction</c>. Syncfusion already
    ///     reports a grouped child's <c>Left</c>/<c>Top</c> in slide-absolute coordinates (verified against
    ///     the group's own coordinates), so no manual transform composition is needed here.
    /// </summary>
    private static IEnumerable<Shape> FlattenShapes(System.Collections.IEnumerable items)
    {
        foreach (var item in items)
            switch (item)
            {
                case IGroupShape group:
                    foreach (var nested in FlattenShapes(group.Shapes)) yield return nested;
                    break;
                case Syncfusion.Presentation.IShape shape:
                    yield return new SfShape(shape);
                    break;
            }
    }

    public override SlideIdentifier Identifier => new(Core.SlideNumber);

    internal byte[] GetPreview()
    {
        var renderer = new PresentationRenderer();
        using var stream = renderer.ConvertToImage(Core, ExportImageFormat.Png);
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }

    public override Slide Clone()
    {
        return new SfSlide(Core.Clone());
    }

    public override bool Equals(ReadOnlySlide? other)
    {
        if (other is null) return false;
        if (other is not SfSlide sfOther) return false;
        if (Shapes.Count() != other.Shapes.Count()) return false;

        var sb = new StringBuilder();

        // this Hash
        sb.Append(Core.SlideNumber);
        foreach (var s in Core.Shapes.OfType<Syncfusion.Presentation.IShape>())
        {
            sb.Append($"|{s.Left:F2},{s.Top:F2},{s.Width:F2},{s.Height:F2}");
            if (s.TextBody?.Paragraphs == null) continue;
            foreach (var p in s.TextBody.Paragraphs)
                sb.Append(p.Text ?? "");
        }

        var thisHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));

        // other Hash
        sb.Clear();
        sb.Append(sfOther.Core.SlideNumber);
        foreach (var s in sfOther.Core.Shapes.OfType<Syncfusion.Presentation.IShape>())
        {
            sb.Append($"|{s.Left:F2},{s.Top:F2},{s.Width:F2},{s.Height:F2}");
            if (s.TextBody?.Paragraphs == null) continue;
            foreach (var p in s.TextBody.Paragraphs)
                sb.Append(p.Text ?? "");
        }

        var otherHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));

        return thisHash == otherHash;
    }
}
