/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Documents
 * File: TextPart.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Domain.Documents.Presentations;

/// <summary>A run of text inside a paragraph, as a reader sees it.</summary>
public abstract class ReadOnlyTextPart
{
    /// <summary>Gets the text of the run.</summary>
    public string Text => ReadOnlyText;

    /// <summary>Gets the text to expose through <see cref="Text" />.</summary>
    protected abstract string ReadOnlyText { get; }
}

/// <summary>A run of text inside a paragraph whose text can be replaced.</summary>
public abstract class TextPart : ReadOnlyTextPart
{
    /// <summary>Gets or sets the text of the run.</summary>
    public new abstract string Text { get; set; }

    /// <inheritdoc />
    protected sealed override string ReadOnlyText => Text;
}
