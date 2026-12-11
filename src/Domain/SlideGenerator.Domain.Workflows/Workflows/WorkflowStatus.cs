/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Workflows
 * File: WorkflowStatus.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Domain.Workflows.Workflows;

/// <summary>The persisted lifecycle status of a workflow.</summary>
public enum WorkflowStatus : byte
{
	/// <summary>Created, not started yet.</summary>
	Pending,

	/// <summary>Running now.</summary>
	Running,

	/// <summary>Paused by the user or by a shutdown; it can be resumed.</summary>
	Paused,

	/// <summary>Every job completed or was skipped by its own condition.</summary>
	Complete,

	/// <summary>At least one job failed.</summary>
	Failed,

	/// <summary>Stopped by the user.</summary>
	Cancelled
}
