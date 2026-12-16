/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Documents
 * File: IPresentationService.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Domain.Documents.Presentations;

namespace SlideGenerator.Application.Documents.Ports;

/// <summary>
///     Defines the contract for opening and summarizing PowerPoint presentations.
///     Hides the Syncfusion <c>Presentation</c> lifecycle from callers.
/// </summary>
public interface IPresentationService
{
	/// <summary>
	///     Opens a presentation in <b>read-write</b> mode asynchronously.
	/// </summary>
	/// <param name="identifier">The presentation to open.</param>
	/// <param name="ct">Token to cancel the opening.</param>
	/// <returns>A handle wrapping the opened presentation.</returns>
	/// <exception cref="System.IO.FileNotFoundException">If the presentation file does not exist.</exception>
	/// <exception cref="System.IO.IOException">If another program keeps the file locked.</exception>
	/// <exception cref="OperationCanceledException">If <paramref name="ct" /> is canceled.</exception>
	Task<Presentation> OpenPresentationAsync(PresentationIdentifier identifier,
		CancellationToken ct = default);

	/// <summary>
	///     Opens a presentation in <b>read</b> mode asynchronously.
	/// </summary>
	/// <param name="identifier">The presentation to open.</param>
	/// <param name="ct">Token to cancel the opening.</param>
	/// <returns>A handle wrapping the opened presentation.</returns>
	/// <exception cref="System.IO.FileNotFoundException">If the presentation file does not exist.</exception>
	/// <exception cref="System.IO.IOException">If another program keeps the file locked.</exception>
	/// <exception cref="OperationCanceledException">If <paramref name="ct" /> is canceled.</exception>
	Task<ReadOnlyPresentation> OpenPresentationReadOnlyAsync(PresentationIdentifier identifier,
		CancellationToken ct = default);

	/// <summary>
	///     Describes a presentation, opening it only for the time it takes and closing it before returning.
	/// </summary>
	/// <param name="identifier">The presentation to describe.</param>
	/// <param name="ct">Token to cancel the opening.</param>
	/// <exception cref="System.IO.FileNotFoundException">If the presentation file does not exist.</exception>
	/// <exception cref="System.IO.IOException">If another program keeps the file locked.</exception>
	/// <exception cref="OperationCanceledException">If <paramref name="ct" /> is canceled.</exception>
	Task<PresentationSummary> SummarizePresentationAsync(PresentationIdentifier identifier,
		CancellationToken ct = default);
}