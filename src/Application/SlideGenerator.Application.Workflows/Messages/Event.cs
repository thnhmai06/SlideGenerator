/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: Event.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideGenerator.Application.Workflows.Models;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Application.Workflows.Messages;

/// <summary>Base of every event: a notification stamped with the time it was raised.</summary>
public abstract record Event : INotification
{
	/// <summary>When the event was raised.</summary>
	public DateTimeOffset Timestamp { get; init; } = TimeProvider.System.GetUtcNow();
}

/// <summary>A workflow was added to the runtime.</summary>
/// <param name="Workflow">Its snapshot.</param>
public sealed record WorkflowAdded(WorkflowView Workflow) : Event;

/// <summary>A workflow changed status.</summary>
/// <param name="Id">The workflow.</param>
/// <param name="Status">The new status.</param>
public sealed record WorkflowStatusChanged(WorkflowId Id, WorkflowStatus Status) : Event;

/// <summary>A workflow was deleted.</summary>
/// <param name="Id">The workflow.</param>
public sealed record WorkflowDeleted(WorkflowId Id) : Event;

/// <summary>A job changed status.</summary>
/// <param name="Id">The workflow.</param>
/// <param name="Job">The job index.</param>
/// <param name="Status">The new status.</param>
public sealed record JobStatusChanged(WorkflowId Id, int Job, JobStatus Status) : Event;

/// <summary>A job made progress.</summary>
/// <param name="Id">The workflow.</param>
/// <param name="Job">The job index.</param>
/// <param name="Phase">The current phase.</param>
/// <param name="Current">How many units are done.</param>
/// <param name="Total">The total number of units, once known.</param>
public sealed record JobProgressed(WorkflowId Id, int Job, string Phase, int Current, int? Total) : Event;

/// <summary>Live progress of one row of a job: not persisted, only published.</summary>
/// <param name="Id">The workflow id.</param>
/// <param name="Job">The job index.</param>
/// <param name="Row">The 1-based row number in the source sheet.</param>
/// <param name="Status">What happens to the row.</param>
/// <param name="Stage">The sub-action in progress, if any.</param>
/// <param name="Note">A detail such as the URL being downloaded.</param>
public sealed record RowProgressed(WorkflowId Id, int Job, int Row, RowStatus Status, RowStage Stage, string? Note) : Event;
