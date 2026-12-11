/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: WorkflowRecord.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Domain.Workflows;
using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Application.Workflows.Models;

/// <summary>
///     Persisted row for one workflow, which fans out into jobs. Holds what is needed to show it and to resume it
///     after a restart.
/// </summary>
/// <param name="WorkflowId">Identifies the workflow and groups every job it spawned.</param>
/// <param name="Name">The display name.</param>
/// <param name="Properties">What the workflow was created from, serialized by whoever created it; opaque here.</param>
/// <param name="LogPath">Path to the single log file shared by every job of this workflow.</param>
/// <param name="CreatedAt">UTC timestamp when the workflow was created.</param>
/// <param name="Status">The workflow's own lifecycle status (what pause/resume/stop act on).</param>
public sealed record WorkflowRecord(
	string WorkflowId,
	string Name,
	string Properties,
	string LogPath,
	DateTimeOffset CreatedAt,
	WorkflowStatus Status = WorkflowStatus.Pending);