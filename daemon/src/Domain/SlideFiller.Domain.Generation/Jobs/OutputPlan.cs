/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Generation
 * File: OutputPlan.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Generation.Recipes;

namespace SlideFiller.Domain.Generation.Jobs;

/// <summary>
///     Represents a single slide-generation unit: one worksheet mapped to one template slide, with every
///     value already resolved from the recipe at spawn time (see <c>Service.BuildJobs</c>) — no id needs
///     to be looked back up against the recipe once a worksheet has started, so a worksheet survives independently of
///     whether the originating recipe still exists.
/// </summary>
/// <param name="Source">
///     The worksheet to read, with its workbook, visible columns and row selection (<see langword="null" />
///     columns or filter meaning all).
/// </param>
/// <param name="Template">The template slide, with the presentation that hosts it.</param>
/// <param name="TextInstructions">Rules for mapping worksheet columns to slide text placeholders.</param>
/// <param name="ImageInstructions">Rules for mapping worksheet columns to slide image shapes.</param>
/// <param name="OutputPath">Absolute path to the presentation for this worksheet.</param>
/// <param name="AllowLocalPaths">
///     Whether a cell value naming an existing local file may be used as an image source; resolved from the
///     request at spawn time.
/// </param>
public sealed record OutputPlan(
	WorksheetSource Source,
	PresentationSource Template,
	IReadOnlyList<TextInstruction> TextInstructions,
	IReadOnlyList<ImageInstruction> ImageInstructions,
	string OutputPath,
	bool AllowLocalPaths = false)
{
	/// <summary>Whether placeholders in the speaker notes of the slides are filled.</summary>
	public bool FillNotes { get; init; }

	/// <summary>Identifier of the worksheet that makes this output.</summary>
	public Guid JobId { get; init; } = Guid.CreateVersion7();

	/// <summary>Identifier of the workbook within its run.</summary>
	public Guid WorkbookId { get; init; }
}