/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Generation
 * File: SlideStatus.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Domain.Generation.Jobs;

/// <summary>What happens to the slide being made.</summary>
public enum SlideStatus
{
	/// <summary>It is being made.</summary>
	Processing,

	/// <summary>It is finished.</summary>
	Done
}
