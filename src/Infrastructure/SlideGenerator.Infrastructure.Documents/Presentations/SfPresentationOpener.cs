/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents
 * File: SfPresentationOpener.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Syncfusion.Presentation;

using SlideGenerator.Application.Documents.Presentations;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Shared;

using Presentation = SlideGenerator.Domain.Documents.Presentations.Presentation;
using Slide = SlideGenerator.Domain.Documents.Presentations.Slide;

namespace SlideGenerator.Infrastructure.Documents.Presentations;

/// <summary>
///     Implementation of <see cref="IPresentationOpener" />.
/// </summary>
internal sealed class SfPresentationOpener : IPresentationOpener
{
    /// <inheritdoc />
    public async Task<Presentation> OpenPresentationAsync(PresentationIdentifier identifier,
        CancellationToken ct = default)
    {
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                return CreatePresentationInstance(identifier);
            }
            catch (IOException ex) when (FileAccessHelper.IsFileLockedException(ex))
            {
                _ = ex;
            }

            await FileAccessHelper.WaitForFileChangeAsync(identifier.PresentationPath, ct).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task<ReadOnlyPresentation> OpenPresentationReadOnlyAsync(PresentationIdentifier identifier,
        CancellationToken ct = default)
    {
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                return CreatePresentationReadOnlyInstance(identifier);
            }
            catch (IOException ex) when (FileAccessHelper.IsFileLockedException(ex))
            {
                _ = ex;
            }

            await FileAccessHelper.WaitForFileChangeAsync(identifier.PresentationPath, ct).ConfigureAwait(false);
        }
    }

    private static SfPresentation CreatePresentationInstance(PresentationIdentifier identifier)
    {
        var presentation = Syncfusion.Presentation.Presentation.Open(identifier.PresentationPath, identifier.PresentationPassword);
        ConfigureFontFallback(presentation);
        return new SfPresentation(presentation, identifier);
    }

    private static SfPresentation CreatePresentationReadOnlyInstance(PresentationIdentifier identifier)
    {
        var fileStream =
            new FileStream(identifier.PresentationPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var presentation = Syncfusion.Presentation.Presentation.Open(fileStream, identifier.PresentationPassword);
        ConfigureFontFallback(presentation);

        return new SfPresentation(presentation, identifier, fileStream);
    }

    // Without a fallback/substitute font, resolving a font missing on this machine (or a script the
    // template's declared font can't render) throws a NullReferenceException deep inside
    // FontSettings.GetFont during text layout — surfaces as a crash from Slide.GetPreview()'s
    // PresentationRenderer.ConvertToImage call, not from anything obviously font-related.
    private static void ConfigureFontFallback(Syncfusion.Presentation.IPresentation presentation)
    {
        presentation.PresentationRenderer = new global::Syncfusion.PresentationRenderer.PresentationRenderer();
        presentation.FontSettings.FallbackFonts.InitializeDefault();
        presentation.FontSettings.SubstituteFont += (_, args) => args.AlternateFontName = "Arial";
    }
}
