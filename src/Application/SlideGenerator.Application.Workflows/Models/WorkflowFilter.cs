/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: WorkflowFilter.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Application.Workflows.Models;

/// <summary>Which workflows a listing returns.</summary>
public enum WorkflowFilter : byte
{
	/// <summary>Workflows that have not finished: pending, running or paused.</summary>
	Active,

	/// <summary>Workflows that ended: complete, failed or cancelled.</summary>
	Finished,

	/// <summary>Every workflow.</summary>
	All
}
