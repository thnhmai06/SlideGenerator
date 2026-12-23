/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: Request.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Recipes;

namespace SlideFiller.Application.Generation.Models;

/// <summary>
///     Represents the user-provided request to start a slide generation process.
/// </summary>
/// <param name="Recipe">The mappings from worksheets to template slides.</param>
/// <param name="Name">The display name of the generation job.</param>
/// <param name="OutputType">The file type of the output presentations. Only <c>.pptx</c> is accepted.</param>
/// <param name="SaveFolder">The root directory where generated presentations will be saved.</param>
/// <param name="AllowLocalPaths">
///     Gets whether local file paths are accepted.
///     When <see langword="true" />, a cell value that matches an existing local file bypasses download
///     and is hard-linked (or copied) to the destination instead.
/// </param>
public sealed record Request(
	Recipe Recipe,
	string Name,
	PresentationType OutputType,
	string SaveFolder,
	bool AllowLocalPaths = false)
{
	/// <summary>
	///     Gets the validated save folder path.
	/// </summary>
	public string SaveFolder { get; init; } = !string.IsNullOrWhiteSpace(SaveFolder)
		? Path.GetFullPath(SaveFolder)
		: throw new ArgumentException("Save folder cannot be null or whitespace.", nameof(SaveFolder));
}

/// <summary>
///     Discriminates why a <see cref="PlannedJob" />'s output path is unusable, if at all. Returned by
///     <see cref="PreviewGeneration" /> so a caller can show every conflict before submitting, using the
///     exact same conflict definition <see cref="StartGeneration" /> enforces at submit time.
/// </summary>
public enum ConflictKind
{
	/// <summary>No conflict — this output path is free to write to.</summary>
	None,

	/// <summary>A job of a different, currently active (running, pending, or paused) request already claims this output path.</summary>
	ConflictsWithActiveRequest,

	/// <summary>
	///     The output file already exists and will be replaced when the job succeeds. A warning only — it does not block
	///     the request.
	/// </summary>
	OverwritesExistingFile
}

/// <summary>
///     Why a planned job cannot run as configured. Unlike a conflict, it is a defect of the request itself.
///     Returned by <see cref="PreviewGeneration" /> and enforced by <see cref="StartGeneration" />.
/// </summary>
public enum JobProblem
{
	/// <summary>No problem.</summary>
	None,

	/// <summary>The source workbook file does not exist.</summary>
	WorkbookNotFound,

	/// <summary>The template presentation file does not exist.</summary>
	TemplateNotFound,

	/// <summary>The template slide index is below 1.</summary>
	InvalidTemplateSlide,

	/// <summary>
	///     The row filter selects nothing by construction: an index range with <c>Start</c> below 1 or <c>End</c> below
	///     <c>Start</c>, or a partition whose count is not positive or whose index is outside <c>0..count-1</c>.
	/// </summary>
	InvalidRowFilter,

	/// <summary>The output path is a workbook, template or fallback image that a job of the same request reads.</summary>
	OverwritesInput,

	/// <summary>The output type is not one presentations are written as.</summary>
	UnsupportedOutputType
}

/// <summary>
///     One job <see cref="StartGeneration" /> would spawn for a <see cref="Request" />, as computed by
///     <see cref="PreviewGeneration" /> — lets a run confirmation dialog show the full fan-out (one job
///     per worksheet source × mapping, see <c>Service.BuildJobs</c>) and every output-path conflict before
///     the request is actually submitted.
/// </summary>
/// <param name="OutputPath">Absolute path this job would write its output presentation to.</param>
/// <param name="Workbook">The source workbook this job reads from.</param>
/// <param name="Worksheet">The source worksheet within <paramref name="Workbook" />.</param>
/// <param name="ConflictKind">Why <see cref="OutputPath" /> is unusable, or <see cref="ConflictKind.None" /> if it is not.</param>
/// <param name="Problem">Why this job cannot run as configured, or <see cref="JobProblem.None" />.</param>
public sealed record PlannedJob(
	string OutputPath,
	WorkbookIdentifier Workbook,
	WorksheetIdentifier Worksheet,
	ConflictKind ConflictKind,
	JobProblem Problem = JobProblem.None)
{
	/// <summary>
	///     Whether the output path collides with an active request — an overwrite warning does not count.
	/// </summary>
	public bool HasBlockingConflict => ConflictKind == ConflictKind.ConflictsWithActiveRequest;

	/// <summary>
	///     Whether this job stops the request from being created: an input problem, or an output-path conflict (an
	///     overwrite warning does not block).
	/// </summary>
	public bool IsBlocked => Problem != JobProblem.None || HasBlockingConflict;
}