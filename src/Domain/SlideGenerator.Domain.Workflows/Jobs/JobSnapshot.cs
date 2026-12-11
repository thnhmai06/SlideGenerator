/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Workflows
 * File: JobSnapshot.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Domain.Workflows.Jobs;

/// <summary>
///     An immutable snapshot of one job of a workflow: what it is (<see cref="Payload" />, opaque to the
///     workflow engine) and where it stands.
/// </summary>
/// <param name="WorkflowId">The workflow the job belongs to.</param>
/// <param name="JobId">The 0-based ordinal of the job within its workflow.</param>
/// <param name="JobStatus">The lifecycle status.</param>
/// <param name="Phase">The name of the phase the job is in, as defined by whoever runs it.</param>
/// <param name="CurrentIndex">The number of units of work already saved.</param>
/// <param name="Payload">What the job has to do, serialized by whoever defined it.</param>
/// <param name="Resource">
///     What the job produces; two active jobs never share a resource. Also what the job is shown as.
/// </param>
/// <param name="Timestamp">When the snapshot was taken.</param>
/// <param name="TotalRows">The number of units of work, when known.</param>
public sealed record JobSnapshot(
	string WorkflowId,
	int JobId,
	JobStatus JobStatus,
	string Phase,
	int CurrentIndex,
	string Payload,
	string Resource,
	DateTimeOffset Timestamp,
	int? TotalRows = null);