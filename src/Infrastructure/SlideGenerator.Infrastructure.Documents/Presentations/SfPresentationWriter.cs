/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents
 * File: SfPresentationWriter.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Documents.Presentations;
using SlideGenerator.Domain.Documents.Presentations;

namespace SlideGenerator.Infrastructure.Documents.Presentations;

/// <summary>Saves and renders the Syncfusion-backed presentation model.</summary>
internal sealed class SfPresentationWriter : IPresentationWriter, ISlideRenderer
{
    /// <inheritdoc />
    public void Save(Presentation presentation)
    {
        ((SfPresentation)presentation).Save();
    }

    /// <inheritdoc />
    public void Save(Presentation presentation, string path)
    {
        ((SfPresentation)presentation).Save(path);
    }

    /// <inheritdoc />
    public void Save(Presentation presentation, Stream stream)
    {
        ((SfPresentation)presentation).Save(stream);
    }

    /// <inheritdoc />
    public byte[] GetPreview(ReadOnlySlide slide)
    {
        return ((SfSlide)slide).GetPreview();
    }
}
