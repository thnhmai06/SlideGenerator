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
    public abstract SizeF SlideSize { get; }

    /// <summary>Gets the shapes to expose through <see cref="Shapes" />.</summary>
    protected abstract IEnumerable<ReadOnlyShape> ReadOnlyShapes { get; }

    /// <summary>Returns an editable copy of the slide.</summary>
    public abstract Slide Clone();

    /// <inheritdoc />
    public abstract bool Equals(ReadOnlySlide? other);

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
