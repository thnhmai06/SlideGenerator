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

/// <summary>Base of every event.</summary>
public abstract record Event : INotification
{
	/// <summary>When it was published.</summary>
	public DateTimeOffset Timestamp { get; init; } = TimeProvider.System.GetUtcNow();
}

/// <summary>A run appeared, with its jobs.</summary>
public sealed record WorkflowAdded(WorkflowView Workflow) : Event;

/// <summary>The row of a run changed; its jobs are not repeated.</summary>
public sealed record WorkflowChanged(WorkflowView Workflow) : Event;

/// <summary>A run is gone.</summary>
public sealed record WorkflowDeleted(string Workflow) : Event;

/// <summary>The queue of runs changed; these are all of it, in order.</summary>
public sealed record WorkflowsReordered(IReadOnlyList<string> Workflows) : Event;

/// <summary>The row of a job changed.</summary>
public sealed record JobChanged(string Workflow, JobView Job) : Event;

/// <summary>A job is gone.</summary>
public sealed record JobDeleted(string Workflow, string Job) : Event;

/// <summary>The queue of the jobs of a run changed; these are all of it, in order.</summary>
public sealed record JobsReordered(string Workflow, IReadOnlyList<string> Jobs) : Event;

/// <summary>A line was written to the log of a run.</summary>
public sealed record WorkflowLogWritten(string Workflow, LogLine Line) : Event;
