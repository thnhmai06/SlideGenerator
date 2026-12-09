/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Documents
 * File: Presentation.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Domain.Documents.Presentations;

/// <summary>A presentation, as a reader sees it. Disposing releases the underlying document.</summary>
public abstract class ReadOnlyPresentation : IDisposable
{
    /// <summary>Gets the slides in order.</summary>
    public IEnumerable<ReadOnlySlide> Slides => ReadOnlySlides;

    /// <summary>Gets the identifier the presentation was opened with.</summary>
    public abstract PresentationIdentifier Identifier { get; }

    /// <summary>Gets the number of slides.</summary>
    public abstract int SlidesCount { get; }

    /// <summary>Gets whether the document is protected against writing.</summary>
    public abstract bool IsWriteProtected { get; }

    /// <summary>Gets the slides to expose through <see cref="Slides" />.</summary>
    protected abstract IEnumerable<ReadOnlySlide> ReadOnlySlides { get; }

    /// <inheritdoc />
    public abstract void Dispose();
}

/// <summary>A presentation whose slides can be added and removed.</summary>
public abstract class Presentation : ReadOnlyPresentation
{
    /// <summary>Gets the slides in order.</summary>
    public new abstract IEnumerable<Slide> Slides { get; }

    /// <inheritdoc />
    protected sealed override IEnumerable<ReadOnlySlide> ReadOnlySlides => Slides;

    /// <summary>Removes the slide at <paramref name="index" />.</summary>
    public abstract void RemoveSlideAt(int index);

    /// <summary>Appends a copy of <paramref name="slide" />.</summary>
    public abstract void AddSlide(ReadOnlySlide slide);

    /// <summary>Removes the encryption of the document.</summary>
    public abstract void RemoveEncryption();

    /// <summary>Removes the write protection of the document.</summary>
    public abstract void RemoveWriteProtection();
}
