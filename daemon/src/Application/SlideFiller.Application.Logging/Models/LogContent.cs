/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Logging
 * File: LogContent.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Application.Logging.Models;

/// <summary>What a line of a log says, as data. A <see cref="SlideFiller.Shared.Problem" /> is content too.</summary>
public abstract record LogContent
{
	/// <summary>One English sentence for whoever reads the log. Nothing depends on its wording.</summary>
	public abstract string Message { get; }
}
