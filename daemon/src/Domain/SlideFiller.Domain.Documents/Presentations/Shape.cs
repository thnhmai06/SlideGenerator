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

	/// <summary>Gets the position and size of the shape.</summary>
	public abstract RectangleF Bounds { get; }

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

/// <summary>A shape of a slide whose picture can be changed.</summary>
public abstract class Shape : ReadOnlyShape
{
	/// <summary>
	///     Gives the shape a picture that is not in the file yet. The file only names it, until the pictures are joined
	///     into a copy of it.
	/// </summary>
	/// <param name="picture">The file name of the picture: <c>{hash}.jpg</c> or <c>{hash}.png</c>.</param>
	/// <exception cref="ArgumentException">The name is not of that form.</exception>
	public abstract void LinkImage(string picture);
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
