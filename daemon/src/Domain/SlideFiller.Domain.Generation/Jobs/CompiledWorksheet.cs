/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Generation
 * File: CompiledWorksheet.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Shared;

namespace SlideFiller.Domain.Generation.Jobs;

/// <summary>The presentation one chosen worksheet would give, and what is in its way.</summary>
/// <param name="Workbook">The path of the workbook.</param>
/// <param name="Worksheet">The name of the worksheet.</param>
/// <param name="Presentation">The path of the presentation.</param>
/// <param name="Rows">The rows left by the row filter, or <see langword="null" /> when they cannot be read.</param>
/// <param name="Problems">What blocks the run.</param>
/// <param name="Warnings">What does not.</param>
public sealed record CompiledWorksheet(
	string Workbook,
	string Worksheet,
	string Presentation,
	int? Rows,
	IReadOnlyList<Problem> Problems,
	IReadOnlyList<Problem> Warnings)
{
	/// <summary>Gets what the workbook is called in the run.</summary>
	public string WorkbookName { get; init; } = "";

	/// <summary>Gets what the worksheet is called in its workbook.</summary>
	public string Name { get; init; } = "";
}

/// <summary>What a request would give.</summary>
/// <param name="Problems">What is wrong with the whole run.</param>
/// <param name="Worksheets">One entry for each chosen worksheet, in the order of the recipe.</param>
public sealed record Compilation(IReadOnlyList<Problem> Problems, IReadOnlyList<CompiledWorksheet> Worksheets);

/// <summary>The run was not started.</summary>
/// <param name="Problems">What is wrong with the whole run.</param>
public sealed record CompileFailed(IReadOnlyList<Problem> Problems, IReadOnlyList<CompiledWorksheet> Worksheets) : Problem
{
	/// <inheritdoc />
	public override string Message => "The run was not started: the request has problems.";
}
