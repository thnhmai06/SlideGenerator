/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Documents
 * File: Shape.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;

namespace SlideGenerator.Domain.Documents.Presentations;

/// <summary>A shape of a slide, as a reader sees it.</summary>
public abstract class ReadOnlyShape
{
    /// <summary>Gets the name of the shape.</summary>
    public abstract string Name { get; }

    /// <summary>Gets the identifier of the shape.</summary>
    public abstract ShapeIdentifier Identifier { get; }

    /// <summary>Gets all the text of the shape.</summary>
    public abstract string DisplayText { get; }

    /// <summary>Gets the position and size of the shape.</summary>
    public abstract RectangleF Bounds { get; }

    /// <summary>Gets the picture bytes of the shape, or <see langword="null" /> when it holds none.</summary>
    public byte[]? ImageData => ReadOnlyImageData;

    /// <summary>Gets the paragraphs of the shape.</summary>
    public IEnumerable<ReadOnlyParagraph> Paragraph => ReadOnlyParagraphs;

    /// <summary>Gets the number of paragraphs.</summary>
    public abstract int ParagraphsCount { get; }

    /// <summary>Gets the picture bytes to expose through <see cref="ImageData" />.</summary>
    protected abstract byte[]? ReadOnlyImageData { get; }

    /// <summary>Gets the paragraphs to expose through <see cref="Paragraph" />.</summary>
    protected abstract IEnumerable<ReadOnlyParagraph> ReadOnlyParagraphs { get; }
}

/// <summary>A shape of a slide whose picture and paragraphs can be changed.</summary>
public abstract class Shape : ReadOnlyShape
{
    /// <summary>Gets or sets the picture bytes of the shape.</summary>
    public new abstract byte[]? ImageData { get; set; }

    /// <summary>Gets the paragraphs of the shape.</summary>
    public new abstract IEnumerable<Paragraph> Paragraph { get; }

    /// <inheritdoc />
    protected sealed override byte[]? ReadOnlyImageData => ImageData;

    /// <inheritdoc />
    protected sealed override IEnumerable<ReadOnlyParagraph> ReadOnlyParagraphs => Paragraph;

    /// <summary>Appends an empty paragraph and returns it.</summary>
    public abstract Paragraph AddParagraph();

    /// <summary>Removes every paragraph.</summary>
    public abstract void ClearParagraph();
}
