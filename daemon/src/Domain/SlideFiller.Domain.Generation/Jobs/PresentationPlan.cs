/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Generation
 * File: PresentationPlan.cs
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
/// <param name="PresentationPath">Absolute path to the presentation for this worksheet.</param>
/// <param name="AllowLocalPaths">
///     Whether a cell value naming an existing local file may be used as an image source; resolved from the
///     request at spawn time.
/// </param>
public sealed record PresentationPlan(
	WorksheetSource Source,
	PresentationSource Template,
	IReadOnlyList<TextInstruction> TextInstructions,
	IReadOnlyList<ImageInstruction> ImageInstructions,
	string PresentationPath,
	bool AllowLocalPaths = false)
{
	/// <summary>Gets whether the placeholders in the speaker notes are filled too.</summary>
	public bool FillNotes { get; init; }

	/// <summary>
	///     Gets the rows to make, as counted when the run was made; <see langword="null" /> in a stored input of an
	///     earlier build.
	/// </summary>
	public int? Rows { get; init; }

	/// <summary>Gets what the workbook is called in the run; fixed when the run starts.</summary>
	public required string WorkbookName { get; init; }

	/// <summary>Gets what the worksheet is called in its workbook; fixed when the run starts.</summary>
	public required string Name { get; init; }
}
