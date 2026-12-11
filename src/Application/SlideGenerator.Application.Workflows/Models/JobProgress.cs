/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: JobProgress.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Application.Workflows.Models;

/// <summary>What a client can show about a job's progress; derived from its state, never persisted on its own.</summary>
/// <param name="Phase">The current phase, free text owned by the job kind.</param>
/// <param name="Current">How many units are done.</param>
/// <param name="Total">The total number of units, once known.</param>
/// <param name="Output">The path of the product, once there is one.</param>
public sealed record JobProgress(string Phase, int Current, int? Total, string? Output)
{
	/// <summary>A job that reports nothing.</summary>
	public static JobProgress None { get; } = new("", 0, null, null);
}
