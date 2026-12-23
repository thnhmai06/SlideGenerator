/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Documents
 * File: IPresentationService.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Shared;

namespace SlideFiller.Application.Documents.Ports;

/// <summary>
///     Defines the contract for opening and summarizing PowerPoint presentations.
/// </summary>
public interface IPresentationService
{
	/// <summary>
	///     Opens a presentation in <b>read-write</b> mode asynchronously.
	/// </summary>
	/// <param name="identifier">The presentation to open.</param>
	/// <param name="ct">Token to cancel the opening.</param>
	/// <returns>The presentation, or a <see cref="TemplateProblem" /> when the file cannot be used.</returns>
	/// <exception cref="OperationCanceledException">If <paramref name="ct" /> is canceled.</exception>
	Task<Result<Presentation>> OpenPresentationAsync(PresentationIdentifier identifier,
		CancellationToken ct = default);

	/// <summary>
	///     Opens a presentation in <b>read</b> mode asynchronously.
	/// </summary>
	/// <param name="identifier">The presentation to open.</param>
	/// <param name="ct">Token to cancel the opening.</param>
	/// <returns>The presentation, or a <see cref="TemplateProblem" /> when the file cannot be used.</returns>
	/// <exception cref="OperationCanceledException">If <paramref name="ct" /> is canceled.</exception>
	Task<Result<ReadOnlyPresentation>> OpenPresentationReadOnlyAsync(PresentationIdentifier identifier,
		CancellationToken ct = default);

	/// <summary>
	///     Describes a presentation, opening it only for the time it takes and closing it before returning.
	/// </summary>
	/// <param name="identifier">The presentation to describe.</param>
	/// <param name="ct">Token to cancel the opening.</param>
	/// <exception cref="OperationCanceledException">If <paramref name="ct" /> is canceled.</exception>
	Task<Result<PresentationSummary>> SummarizePresentationAsync(PresentationIdentifier identifier,
		CancellationToken ct = default);
}