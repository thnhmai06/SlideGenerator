/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Documents
 * File: ISlideRenderer.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Domain.Documents.Presentations;

namespace SlideGenerator.Application.Documents.Ports;

/// <summary>Renders slides as pictures.</summary>
public interface ISlideRenderer
{
	/// <summary>
	///     Gets a PNG preview of each slide, rendering the ones that are not stored yet. A slide that cannot be rendered
	///     does not stop the others.
	/// </summary>
	/// <param name="presentation">The presentation that holds the slides.</param>
	/// <param name="slides">The slides to render.</param>
	/// <param name="ct">Token to stop before the next slide.</param>
	/// <returns>One result per requested slide, in the requested order.</returns>
	/// <exception cref="System.IO.FileNotFoundException">If the presentation file does not exist.</exception>
	/// <exception cref="System.IO.IOException">If another program keeps the file locked.</exception>
	/// <exception cref="OperationCanceledException">If <paramref name="ct" /> is canceled.</exception>
	Task<IReadOnlyList<SlidePreview>> RenderAsync(PresentationIdentifier presentation,
		IReadOnlyList<SlideIdentifier> slides, CancellationToken ct = default);
}

/// <summary>The preview of one slide: either the picture or why there is none.</summary>
/// <param name="Slide">The slide that was requested.</param>
/// <param name="Path">The path of the PNG file, or <see langword="null" /> when the slide cannot be rendered.</param>
/// <param name="Error">Why the slide cannot be rendered, or <see langword="null" /> when it was.</param>
public sealed record SlidePreview(SlideIdentifier Slide, string? Path, string? Error);
