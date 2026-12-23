/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Shared
 * File: ProblemException.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Shared;

/// <summary>A <see cref="Shared.Problem" /> raised by a caller that cannot go on without the result.</summary>
public sealed class ProblemException(Problem problem) : Exception(problem.Message)
{
	/// <summary>What went wrong.</summary>
	public Problem Problem { get; } = problem;
}
