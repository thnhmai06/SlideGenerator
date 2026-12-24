/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Documents
 * File: TextBox.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Domain.Documents.Presentations;

/// <summary>
///     A place on a slide or in its notes that text can be typed into, as a reader sees it: a shape, a cell of a table, a
///     box of a SmartArt graphic, a title of a chart.
/// </summary>
public abstract class ReadOnlyTextBox
{
	/// <summary>Gets all the text of the box.</summary>
	public abstract string DisplayText { get; }

	/// <summary>Gets the paragraphs of the box.</summary>
	public IEnumerable<ReadOnlyParagraph> Paragraphs => ReadOnlyParagraphs;

	/// <summary>Gets the number of paragraphs.</summary>
	public abstract int ParagraphCount { get; }

	/// <summary>Gets the paragraphs to expose through <see cref="Paragraphs" />.</summary>
	protected abstract IEnumerable<ReadOnlyParagraph> ReadOnlyParagraphs { get; }
}

/// <summary>A place that text can be typed into, whose paragraphs can be changed.</summary>
public abstract class TextBox : ReadOnlyTextBox
{
	/// <summary>Gets the paragraphs of the box.</summary>
	public new abstract IEnumerable<Paragraph> Paragraphs { get; }

	/// <inheritdoc />
	protected sealed override IEnumerable<ReadOnlyParagraph> ReadOnlyParagraphs => Paragraphs;

	/// <summary>Appends an empty paragraph formatted like another one and returns it.</summary>
	/// <param name="source">The paragraph whose format is copied. It may have been removed from the box.</param>
	public abstract Paragraph AddParagraph(Paragraph source);

	/// <summary>Removes every paragraph.</summary>
	public abstract void ClearParagraph();
}
