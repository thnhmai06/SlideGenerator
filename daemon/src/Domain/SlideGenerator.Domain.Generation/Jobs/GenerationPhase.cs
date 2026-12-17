/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Generation
 * File: GenerationPhase.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Domain.Generation.Jobs;

/// <summary>Where a slide job is in producing its output file.</summary>
public enum GenerationPhase
{
	/// <summary>The working file is being created from the template.</summary>
	CreatingOutput,

	/// <summary>The rows are being turned into slides.</summary>
	Generating,

	/// <summary>The working file is complete and is being moved onto the output path.</summary>
	Committing,

	/// <summary>The output has been committed.</summary>
	Done
}