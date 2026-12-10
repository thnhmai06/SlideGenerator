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

	/// <summary>Gets the paragraphs of the shape.</summary>
	public IEnumerable<ReadOnlyParagraph> Paragraphs => ReadOnlyParagraphs;

	/// <summary>Gets the number of paragraphs.</summary>
	public abstract int ParagraphCount { get; }

	/// <summary>Gets the paragraphs to expose through <see cref="Paragraphs" />.</summary>
	protected abstract IEnumerable<ReadOnlyParagraph> ReadOnlyParagraphs { get; }

	/// <summary>Gets the picture bytes of the shape, or <see langword="null" /> when it holds none.</summary>
	public byte[]? Image => ReadOnlyImage; // TODO: Lazy-load

	/// <summary>Gets the picture bytes to expose through <see cref="Image" />.</summary>
	protected abstract byte[]? ReadOnlyImage { get; } // TODO: Lazy-load

	/// <summary>Gets whether the shape holds a picture, without reading its bytes.</summary>
	public virtual bool HasImage => Image != null;
}

/// <summary>A shape of a slide whose picture and paragraphs can be changed.</summary>
public abstract class Shape : ReadOnlyShape
{
	/// <summary>Gets or sets the picture bytes of the shape.</summary>
	public new abstract byte[]? Image { get; set; }

	/// <summary>Gets the paragraphs of the shape.</summary>
	public new abstract IEnumerable<Paragraph> Paragraphs { get; }

	/// <inheritdoc />
	protected sealed override byte[]? ReadOnlyImage => Image;

	/// <inheritdoc />
	protected sealed override IEnumerable<ReadOnlyParagraph> ReadOnlyParagraphs => Paragraphs;

	/// <summary>Appends an empty paragraph and returns it.</summary>
	public abstract Paragraph AddParagraph();

	/// <summary>Removes every paragraph.</summary>
	public abstract void ClearParagraph();
}

/// <summary>
///     Identifies a shape by its name within an already-known slide context.
///     Use alongside <see cref="SlideIdentifier" /> and <see cref="PresentationIdentifier" />
///     when parent context is supplied separately.
/// </summary>
/// <param name="Name">The unique name of the shape (e.g., "Rectangle 1").</param>
public readonly record struct ShapeIdentifier(string Name);

/// <summary>Describes a shape of a slide.</summary>
/// <param name="Shape">Identifies the summarized shape.</param>
/// <param name="Bounds">The position and size of the shape.</param>
public record ShapeSummary(ShapeIdentifier Shape, RectangleF Bounds);