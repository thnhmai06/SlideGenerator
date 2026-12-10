/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Documents
 * File: Slide.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;

namespace SlideGenerator.Domain.Documents.Presentations;

/// <summary>A slide of a presentation, as a reader sees it.</summary>
public abstract class ReadOnlySlide : IEquatable<ReadOnlySlide>
{
	/// <summary>Gets the shapes of the slide, nested group shapes flattened.</summary>
	public IEnumerable<ReadOnlyShape> Shapes => ReadOnlyShapes;

	/// <summary>Gets the identifier of the slide.</summary>
	public abstract SlideIdentifier Identifier { get; }

	/// <summary>Gets the size of the slide.</summary>
	public abstract SizeF Size { get; }

	/// <summary>Gets the text placeholders found on the slide, each listed once.</summary>
	public abstract IReadOnlyList<string> Placeholders { get; }

	/// <summary>Gets the shapes to expose through <see cref="Shapes" />.</summary>
	protected abstract IEnumerable<ReadOnlyShape> ReadOnlyShapes { get; }

	/// <summary>
	///     Gets the path of a PNG preview of the slide, rendering it first when none is stored yet.
	/// </summary>
	/// <returns>The path of the preview, or <see langword="null" /> when it cannot be produced.</returns>
	public abstract string? GetPreview();

	/// <summary>Describes the slide.</summary>
	public SlideSummary Summarize()
	{
		var imageShapes = Shapes
			.Where(shape => shape.HasImage)
			.Select(shape => new ShapeSummary(new ShapeIdentifier(shape.Name), shape.Bounds))
			.ToList();
		return new SlideSummary(Identifier, Placeholders, imageShapes, Size);
	}

	/// <inheritdoc />
	public abstract bool Equals(ReadOnlySlide? other);

	/// <summary>Returns an editable copy of the slide.</summary>
	public abstract Slide Clone();

	/// <inheritdoc />
	public override bool Equals(object? obj)
	{
		return obj is ReadOnlySlide other && Equals(other);
	}

	/// <inheritdoc />
	public override int GetHashCode()
	{
		return Identifier.GetHashCode();
	}
}

/// <summary>A slide of a presentation whose shapes can be changed.</summary>
public abstract class Slide : ReadOnlySlide
{
	/// <summary>Gets the shapes of the slide, nested group shapes flattened.</summary>
	public new abstract IEnumerable<Shape> Shapes { get; }

	/// <inheritdoc />
	protected sealed override IEnumerable<ReadOnlyShape> ReadOnlyShapes => Shapes;
}

/// <summary>
///     Identifies a slide by its 1-based index within an already-known presentation context.
///     Use alongside <see cref="PresentationIdentifier" /> when presentation context is supplied separately.
/// </summary>
/// <param name="Index">The 1-based index of the slide. Guaranteed to be at least 1.</param>
public readonly record struct SlideIdentifier(int Index)
{
	/// <summary>
	///     Gets the 1-based index of the slide. Guaranteed to be at least 1.
	/// </summary>
	public int Index { get; init; } = Math.Max(1, Index);
}

/// <summary>Describes a slide of a presentation.</summary>
/// <param name="Slide">Identifies the summarized slide.</param>
/// <param name="Placeholders">The text placeholders found on the slide.</param>
/// <param name="ImageShapes">The shapes of the slide that hold a picture.</param>
/// <param name="Size">The size of the slide.</param>
public sealed record SlideSummary(
	SlideIdentifier Slide,
	IReadOnlyList<string> Placeholders,
	IReadOnlyList<ShapeSummary> ImageShapes,
	SizeF Size);