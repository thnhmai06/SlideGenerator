/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Documents
 * File: Paragraph.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Domain.Documents.Presentations;

/// <summary>A paragraph of a shape, as a reader sees it.</summary>
public abstract class ReadOnlyParagraph
{
    /// <summary>Gets the text runs of the paragraph.</summary>
    public IEnumerable<ReadOnlyTextPart> TextParts => ReadOnlyTextParts;

    /// <summary>Gets the number of text runs.</summary>
    public abstract int TextPartsCount { get; }

    /// <summary>Gets the runs to expose through <see cref="TextParts" />.</summary>
    protected abstract IEnumerable<ReadOnlyTextPart> ReadOnlyTextParts { get; }
}

/// <summary>A paragraph of a shape whose text runs can be added and removed.</summary>
public abstract class Paragraph : ReadOnlyParagraph
{
    /// <summary>Gets the text runs of the paragraph.</summary>
    public new abstract IEnumerable<TextPart> TextParts { get; }

    /// <inheritdoc />
    protected sealed override IEnumerable<ReadOnlyTextPart> ReadOnlyTextParts => TextParts;

    /// <summary>Appends a copy of <paramref name="textPart" />'s formatting as a new run and returns it.</summary>
    public abstract TextPart AddTextPart(TextPart textPart);

    /// <summary>Removes the run at <paramref name="index" />.</summary>
    public abstract void RemoveAt(int index);
}
