/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: CompiledJob.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Workflows.Workflows;
using SlideFiller.Shared;

namespace SlideFiller.Application.Generation.Models;

/// <summary>The file one chosen worksheet would give, and what is in its way.</summary>
/// <param name="Workbook">The path of the workbook.</param>
/// <param name="Worksheet">The name of the worksheet.</param>
/// <param name="Output">The path of the presentation.</param>
/// <param name="Records">The records left by the row filter, or <see langword="null" /> when they cannot be read.</param>
/// <param name="Problems">What blocks the run.</param>
/// <param name="Warnings">What does not.</param>
public sealed record CompiledJob(
	string Workbook,
	string Worksheet,
	string Output,
	int? Records,
	IReadOnlyList<Problem> Problems,
	IReadOnlyList<Problem> Warnings);

/// <summary>The run was not started.</summary>
/// <param name="Jobs">Every chosen worksheet with its findings.</param>
public sealed record CompileFailed(IReadOnlyList<CompiledJob> Jobs) : Problem
{
	/// <inheritdoc />
	public override string Message => "The run was not started: the request has problems.";
}

/// <summary>A run that was started.</summary>
/// <param name="Workflow">The id of its workflow.</param>
public sealed record GenerationRun(WorkflowId Workflow);
