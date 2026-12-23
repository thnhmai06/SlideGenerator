/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Workflows
 * File: JobProgress.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Domain.Workflows.Jobs;

/// <summary>How far a job is; <paramref name="Total" /> is <see langword="null" /> until it is known.</summary>
public sealed record JobProgress(int Current, int? Total)
{
	/// <summary>Nothing is known.</summary>
	public static JobProgress None { get; } = new(0, null);
}
