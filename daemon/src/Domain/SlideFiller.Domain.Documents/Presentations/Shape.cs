/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Documents
 * File: Shape.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;

namespace SlideFiller.Domain.Documents.Presentations;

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

	/// <summary>Gets whether the shape holds a picture, without reading its bytes.</summary>
	public virtual bool HasImage
	{
		get
		{
			using var image = OpenImage();
			return image != null;
		}
	}

	/// <summary>Opens the picture of the shape for reading.</summary>
	/// <returns>
	///     A readable stream positioned at 0 that the caller disposes, or <see langword="null" /> when the shape holds no
	///     picture.
	/// </returns>
	public abstract Stream? OpenImage();
}

/// <summary>A shape of a slide whose picture and paragraphs can be changed.</summary>
public abstract class Shape : ReadOnlyShape
{
	/// <summary>Gets the paragraphs of the shape.</summary>
	public new abstract IEnumerable<Paragraph> Paragraphs { get; }

	/// <inheritdoc />
	protected sealed override IEnumerable<ReadOnlyParagraph> ReadOnlyParagraphs => Paragraphs;

	/// <summary>Replaces the picture of the shape.</summary>
	/// <param name="image">The encoded picture, read from its current position to the end.</param>
	public abstract void SetImage(Stream image);

	/// <summary>Appends an empty paragraph formatted like another one and returns it.</summary>
	/// <param name="source">The paragraph whose format is copied. It may have been removed from the shape.</param>
	public abstract Paragraph AddParagraph(Paragraph source);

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

/// <summary>Describes a shape of a slide. Sizes and positions are pixels at 96 dpi.</summary>
/// <param name="Name">The name of the shape.</param>
/// <param name="X">The distance from the left edge of the slide.</param>
/// <param name="Y">The distance from the top edge of the slide.</param>
/// <param name="Width">The width of the shape.</param>
/// <param name="Height">The height of the shape.</param>
public sealed record ShapeSummary(string Name, float X, float Y, float Width, float Height);
