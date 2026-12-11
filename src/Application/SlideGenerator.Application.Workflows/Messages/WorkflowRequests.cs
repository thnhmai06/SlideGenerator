/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: WorkflowRequests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Domain.Workflows.Control;
using Mediator;
using SlideGenerator.Application.Workflows.Models;
using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Application.Workflows.Messages;

/// <summary>Pauses a running workflow.</summary>
/// <param name="Id">The workflow.</param>
public sealed record PauseWorkflow(WorkflowId Id) : IRequest<ControlOutcome>;

/// <summary>Resumes a paused workflow.</summary>
/// <param name="Id">The workflow.</param>
public sealed record ResumeWorkflow(WorkflowId Id) : IRequest<ControlOutcome>;

/// <summary>Stops a workflow that has not finished.</summary>
/// <param name="Id">The workflow.</param>
public sealed record StopWorkflow(WorkflowId Id) : IRequest<ControlOutcome>;

/// <summary>Pauses every running workflow; the result is how many paused.</summary>
public sealed record PauseAll : IRequest<int>;

/// <summary>Stops every workflow that has not finished; the result is how many stopped.</summary>
public sealed record StopAll : IRequest<int>;

/// <summary>Deletes a workflow with its rows and log; the result is <see langword="false" /> when it is unknown.</summary>
/// <param name="Id">The workflow.</param>
public sealed record DeleteWorkflow(WorkflowId Id) : IRequest<bool>;

/// <summary>Deletes every finished workflow; the result is how many were deleted.</summary>
public sealed record DeleteFinished : IRequest<int>;

/// <summary>Lists workflows.</summary>
/// <param name="Filter">Which ones.</param>
public sealed record ListWorkflows(WorkflowFilter Filter) : IRequest<IReadOnlyList<WorkflowView>>;

/// <summary>Gets one workflow; the result is <see langword="null" /> when it is unknown.</summary>
/// <param name="Id">The workflow.</param>
/// <param name="IncludeLogs">Whether to read its log file, which is the expensive part.</param>
public sealed record GetWorkflow(WorkflowId Id, bool IncludeLogs) : IRequest<WorkflowDetail?>;
