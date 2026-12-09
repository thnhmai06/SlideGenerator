/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Document
 * File: Paragraph.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */


namespace SlideGenerator.Application.Documents.Presentations;

/// <summary>
///     Represents a read-only view of a paragraph in a shape.
/// </summary>
public interface IReadOnlyParagraph
{
    /// <summary>
    ///     Gets the collection of text parts within the paragraph.
    /// </summary>
    IEnumerable<IReadOnlyTextPart> TextParts { get; }

    /// <summary>
    ///     Gets the total number of text parts in the paragraph.
    /// </summary>
    int TextPartsCount { get; }
}

/// <summary>
///     Represents a paragraph in a shape that can be modified.
/// </summary>
public interface IParagraph : IReadOnlyParagraph
{
    /// <summary>
    ///     Gets the collection of text parts within the paragraph.
    /// </summary>
    new IEnumerable<ITextPart> TextParts { get; }

    /// <inheritdoc />
    IEnumerable<IReadOnlyTextPart> IReadOnlyParagraph.TextParts => TextParts;

    /// <summary>
    ///     Adds a text part to the end of the paragraph.
    /// </summary>
    /// <param name="textPart">The text part to add.</param>
    /// <returns>The added text part.</returns>
    ITextPart AddTextPart(ITextPart textPart);

    /// <summary>
    ///     Removes the text part at the specified index.
    /// </summary>
    /// <param name="index">The 0-based index of the text part to remove.</param>
    void RemoveAt(int index);
}
