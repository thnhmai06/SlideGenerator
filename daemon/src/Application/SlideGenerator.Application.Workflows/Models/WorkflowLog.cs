/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: WorkflowLog.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Application.Workflows.Models;

/// <summary>The ambient scope names of a workflow's log, ordered from the outermost.</summary>
public static class WorkflowLog
{
	/// <summary>The scope that holds the workflow id.</summary>
	public const string WorkflowId = "WorkflowId";

	/// <summary>The scope that holds the job index.</summary>
	public const string JobIndex = "JobIndex";

	/// <summary>The scope that holds the row index, opened by jobs that work on rows.</summary>
	public const string RowIndex = "RowIndex";

	/// <summary>All scope names in order, as the file logger factory expects them.</summary>
	public static IReadOnlyList<string> Scopes { get; } = [WorkflowId, JobIndex, RowIndex];

	/// <summary>Gets the path of a workflow's log file.</summary>
	/// <param name="folder">The folder that holds the workflow logs.</param>
	/// <param name="id">The workflow.</param>
	public static string PathOf(string folder, WorkflowId id)
	{
		return Path.Combine(folder, $"{id.Value}.log");
	}
}