/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Documents
 * File: Slide.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;

namespace SlideFiller.Domain.Documents.Presentations;

/// <summary>A slide of a presentation, as a reader sees it.</summary>
public abstract class ReadOnlySlide : IEquatable<ReadOnlySlide>
{
	/// <summary>Gets the shapes of the slide, nested group shapes flattened.</summary>
	public IEnumerable<ReadOnlyShape> Shapes => ReadOnlyShapes;

	/// <summary>Gets the identifier of the slide.</summary>
	public abstract SlideIdentifier Identifier { get; }

	/// <summary>Gets the size of the slide.</summary>
	public abstract SizeF Size { get; }

	/// <summary>Gets every text box of the slide, those inside tables, charts and SmartArt graphics included.</summary>
	public IEnumerable<ReadOnlyTextBox> TextBoxes => ReadOnlyTextBoxes;

	/// <summary>Gets the text box of the speaker notes, or <see langword="null" /> when the slide has none.</summary>
	public ReadOnlyTextBox? Notes => ReadOnlyNotes;

	/// <summary>Gets the text placeholders found in the text boxes of the slide, each listed once.</summary>
	public abstract IReadOnlyList<string> Placeholders { get; }

	/// <summary>Gets the text placeholders found in the speaker notes, each listed once.</summary>
	public abstract IReadOnlyList<string> NotePlaceholders { get; }

	/// <summary>Gets the names of the things on the slide that a copy in another presentation does not have.</summary>
	public abstract IReadOnlyList<string> Uncopyable { get; }

	/// <summary>Gets the shapes to expose through <see cref="Shapes" />.</summary>
	protected abstract IEnumerable<ReadOnlyShape> ReadOnlyShapes { get; }

	/// <summary>Gets the text boxes to expose through <see cref="TextBoxes" />.</summary>
	protected abstract IEnumerable<ReadOnlyTextBox> ReadOnlyTextBoxes { get; }

	/// <summary>Gets the text box to expose through <see cref="Notes" />.</summary>
	protected abstract ReadOnlyTextBox? ReadOnlyNotes { get; }

	/// <inheritdoc />
	public abstract bool Equals(ReadOnlySlide? other);

	/// <summary>Describes the slide.</summary>
	public SlideSummary Summarize()
	{
		var pictures = Shapes
			.Where(shape => shape.HasImage)
			.Select(shape => new ShapeSummary(shape.Name, shape.Bounds.X, shape.Bounds.Y, shape.Bounds.Width,
				shape.Bounds.Height))
			.ToList();
		return new SlideSummary(Identifier.Index, Size.Width, Size.Height, Placeholders, NotePlaceholders, pictures);
	}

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

/// <summary>A slide of a presentation whose shapes and texts can be changed.</summary>
public abstract class Slide : ReadOnlySlide
{
	/// <summary>Gets the shapes of the slide, nested group shapes flattened.</summary>
	public new abstract IEnumerable<Shape> Shapes { get; }

	/// <inheritdoc />
	protected sealed override IEnumerable<ReadOnlyShape> ReadOnlyShapes => Shapes;

	/// <inheritdoc cref="ReadOnlySlide.TextBoxes" />
	public new abstract IReadOnlyList<TextBox> TextBoxes { get; }

	/// <inheritdoc />
	protected sealed override IEnumerable<ReadOnlyTextBox> ReadOnlyTextBoxes => TextBoxes;

	/// <inheritdoc cref="ReadOnlySlide.Notes" />
	public new abstract TextBox? Notes { get; }

	/// <inheritdoc />
	protected sealed override ReadOnlyTextBox? ReadOnlyNotes => Notes;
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

/// <summary>Describes a slide of a presentation. Sizes and positions are pixels at 96 dpi.</summary>
/// <param name="Slide">The slide, from 1.</param>
/// <param name="Width">The width of the slide.</param>
/// <param name="Height">The height of the slide.</param>
/// <param name="Placeholders">The text placeholders found on the slide.</param>
/// <param name="NotePlaceholders">The text placeholders found in its speaker notes.</param>
/// <param name="Shapes">The shapes that can take a picture, from back to front.</param>
public sealed record SlideSummary(
	int Slide,
	float Width,
	float Height,
	IReadOnlyList<string> Placeholders,
	IReadOnlyList<string> NotePlaceholders,
	IReadOnlyList<ShapeSummary> Shapes);
