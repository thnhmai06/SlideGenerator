/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Documents
 * File: IPresentationOpener.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Domain.Documents.Presentations;

namespace SlideGenerator.Application.Documents.Presentations;

/// <summary>
///     Defines the contract for opening PowerPoint presentations.
///     Hides the Syncfusion <c>Presentation</c> lifecycle from callers.
/// </summary>
public interface IPresentationOpener
{
    /// <summary>
    ///     Opens a presentation in <b>read-write</b> mode asynchronously.
    ///     If the file is locked by another process, waits for the lock to release via
    ///     <see cref="System.IO.FileSystemWatcher" /> before retrying.
    /// </summary>
    /// <param name="identifier">The presentation to open.</param>
    /// <param name="ct">Token to cancel the wait.</param>
    /// <returns>A handle wrapping the opened presentation.</returns>
    /// <exception cref="System.IO.FileNotFoundException">If the presentation file does not exist.</exception>
    /// <exception cref="OperationCanceledException">If <paramref name="ct" /> is canceled while waiting.</exception>
    Task<Presentation> OpenPresentationAsync(PresentationIdentifier identifier,
        CancellationToken ct = default);

    /// <summary>
    ///     Opens a presentation in <b>read</b> mode asynchronously.
    ///     If the file is locked by another process, waits for the lock to release via
    ///     <see cref="System.IO.FileSystemWatcher" /> before retrying.
    /// </summary>
    /// <param name="identifier">The presentation to open.</param>
    /// <param name="ct">Token to cancel the wait.</param>
    /// <returns>A handle wrapping the opened presentation.</returns>
    /// <exception cref="System.IO.FileNotFoundException">If the presentation file does not exist.</exception>
    /// <exception cref="OperationCanceledException">If <paramref name="ct" /> is canceled while waiting.</exception>
    Task<ReadOnlyPresentation> OpenPresentationReadOnlyAsync(PresentationIdentifier identifier,
        CancellationToken ct = default);
}

/// <summary>
///     Writes an opened <see cref="Presentation" /> to disk or to a stream.
/// </summary>
public interface IPresentationWriter
{
    /// <summary>Saves the presentation back to the file it was opened from.</summary>
    void Save(Presentation presentation);

    /// <summary>Saves the presentation to <paramref name="path" />.</summary>
    void Save(Presentation presentation, string path);

    /// <summary>Saves the presentation to <paramref name="stream" />.</summary>
    void Save(Presentation presentation, Stream stream);
}

/// <summary>
///     Renders a slide to a picture.
/// </summary>
public interface ISlideRenderer
{
    /// <summary>Returns the PNG bytes of <paramref name="slide" /> rendered at its size.</summary>
    byte[] GetPreview(ReadOnlySlide slide);
}
