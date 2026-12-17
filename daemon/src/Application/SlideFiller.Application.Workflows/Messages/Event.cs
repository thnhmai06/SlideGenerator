/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Workflows
 * File: Event.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideFiller.Application.Logging.Models;
using SlideFiller.Application.Workflows.Models;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Domain.Workflows.Workflows;

namespace SlideFiller.Application.Workflows.Messages;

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
/// <param name="Error">Why the job failed, when it did.</param>
public sealed record JobStatusChanged(WorkflowId Id, int Job, JobStatus Status, string? Error = null) : Event;

/// <summary>A job made progress.</summary>
/// <param name="Id">The workflow.</param>
/// <param name="Job">The job index.</param>
/// <param name="Phase">The current phase.</param>
/// <param name="Current">How many units are done.</param>
/// <param name="Total">The total number of units, once known.</param>
public sealed record JobProgressed(WorkflowId Id, int Job, string Phase, int Current, int? Total) : Event;

/// <summary>A line was written to a workflow's log.</summary>
/// <param name="Id">The workflow.</param>
/// <param name="Entry">The entry, as <see cref="GetWorkflowLogs" /> returns it.</param>
public sealed record WorkflowLogWritten(WorkflowId Id, LogEntry Entry) : Event;
