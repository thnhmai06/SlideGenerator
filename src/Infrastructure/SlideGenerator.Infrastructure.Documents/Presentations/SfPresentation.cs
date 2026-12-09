/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents
 * File: SfPresentation.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Syncfusion.Presentation;
using SyncfusionPresentation = Syncfusion.Presentation.IPresentation;

using SlideGenerator.Domain.Documents.Presentations;

using Presentation = SlideGenerator.Domain.Documents.Presentations.Presentation;
using Slide = SlideGenerator.Domain.Documents.Presentations.Slide;

namespace SlideGenerator.Infrastructure.Documents.Presentations;

/// <summary>
///     Wraps a Syncfusion Presentation and its FileStream for proper disposal and saving.
/// </summary>
internal sealed class SfPresentation(
    SyncfusionPresentation core,
    PresentationIdentifier identifier,
    FileStream? fileStream = null) : Presentation
{
    public override IEnumerable<Slide> Slides
    {
        get { return core.Slides.Select(slide => new SfSlide(slide)); }
    }

    public override PresentationIdentifier Identifier { get; } = identifier;

    public override int SlidesCount => core.Slides.Count;

    public override bool IsWriteProtected => core.IsWriteProtected;

    /// <summary>
    ///     Disposes of the presentation and any underlying file streams.
    /// </summary>
    public override void Dispose()
    {
        core.Dispose();
        fileStream?.Dispose();
    }

    public override void RemoveSlideAt(int index)
    {
        core.Slides.RemoveAt(index);
    }

    public override void AddSlide(ReadOnlySlide slide)
    {
        core.Slides.Add(((SfSlide)slide).Core, PasteOptions.SourceFormatting);
    }

    public override void RemoveEncryption()
    {
        core.RemoveEncryption();
    }

    public override void RemoveWriteProtection()
    {
        core.RemoveWriteProtection();
    }

    internal void Save(string path)
    {
        core.Save(path);
    }

    internal void Save(Stream stream)
    {
        core.Save(stream);
    }

    /// <summary>
    ///     Saves the presentation to its original location.
    /// </summary>
    internal void Save()
    {
        if (fileStream == null)
            core.Save(Identifier.PresentationPath);
        else
            core.Save(fileStream);
    }
}
