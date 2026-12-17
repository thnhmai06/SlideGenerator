/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: WorkflowView.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Application.Workflows.Models;

/// <summary>A detached snapshot of a workflow for clients.</summary>
/// <param name="Id">The workflow id.</param>
/// <param name="Kind">The workflow kind.</param>
/// <param name="Name">The display name.</param>
/// <param name="Status">The status when the snapshot was taken.</param>
/// <param name="Created">When the workflow was created.</param>
/// <param name="Finished">When it finished, if it has.</param>
/// <param name="Jobs">Its jobs, by index.</param>
public sealed record WorkflowView(
	WorkflowId Id,
	string Kind,
	string Name,
	WorkflowStatus Status,
	DateTimeOffset Created,
	DateTimeOffset? Finished,
	IReadOnlyList<JobView> Jobs);

/// <summary>A detached snapshot of a job for clients.</summary>
/// <param name="Index">The job's index in its workflow.</param>
/// <param name="Kind">The job kind.</param>
/// <param name="Status">The status when the snapshot was taken.</param>
/// <param name="Phase">The current phase.</param>
/// <param name="Current">How many units are done.</param>
/// <param name="Total">The total number of units, once known.</param>
/// <param name="Output">The path of the product, once there is one.</param>
/// <param name="Error">
///     Why the job failed, when it did since the daemon started; the log keeps the reason of earlier failures.
/// </param>
public sealed record JobView(
	int Index,
	string Kind,
	JobStatus Status,
	string Phase,
	int Current,
	int? Total,
	string? Output,
	string? Error = null);