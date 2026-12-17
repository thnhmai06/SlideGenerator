/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Generation
 * File: StartResult.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Application.Generation.Models;

/// <summary>The outcome of asking to start a generation.</summary>
public abstract record StartResult
{
	private StartResult()
	{
	}

	/// <summary>The generation was persisted and is running.</summary>
	/// <param name="WorkflowId">The id of the new workflow.</param>
	public sealed record Started(WorkflowId WorkflowId) : StartResult;

	/// <summary>Nothing was started because at least one planned job cannot run.</summary>
	/// <param name="Jobs">The plan, with the problems and conflicts that block it.</param>
	public sealed record Blocked(IReadOnlyList<PlannedJob> Jobs) : StartResult;
}