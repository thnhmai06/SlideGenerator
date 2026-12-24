/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Workflows
 * File: WorkflowLog.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Workflows.Workflows;

namespace SlideFiller.Application.Workflows.Models;

/// <summary>Where the log of a run is.</summary>
public static class WorkflowLog
{
	/// <summary>Gets the path of the log of a run in <paramref name="folder" />.</summary>
	public static string PathOf(string folder, WorkflowId id)
	{
		return Path.Combine(folder, $"{id.Value}.log");
	}
}
