/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Documents
 * File: SlideIdentifier.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Domain.Documents.Presentations;

/// <summary>
///     Identifies a slide by its 1-based index within an already-known presentation context.
///     Use alongside <see cref="PresentationIdentifier" /> when presentation context is supplied separately.
/// </summary>
/// <param name="SlideIndex">The 1-based index of the slide. Guaranteed to be at least 1.</param>
public readonly record struct SlideIdentifier(int SlideIndex)
{
    /// <summary>
    ///     Gets the 1-based index of the slide. Guaranteed to be at least 1.
    /// </summary>
    public int SlideIndex { get; init; } = Math.Max(1, SlideIndex);
}