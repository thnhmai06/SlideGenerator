/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Workflows
 * File: WorkflowRequests.cs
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
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Workflows;

namespace SlideFiller.Application.Workflows.Messages;

/// <summary>Pauses a running workflow.</summary>
/// <param name="Id">The workflow.</param>
public sealed record PauseWorkflow(WorkflowId Id) : IRequest<ControlOutcome>;

/// <summary>Resumes every job of a workflow that is paused, failed or not started.</summary>
/// <param name="Id">The workflow.</param>
public sealed record ResumeWorkflow(WorkflowId Id) : IRequest<ControlOutcome>;

/// <summary>Stops a workflow that has not finished.</summary>
/// <param name="Id">The workflow.</param>
public sealed record StopWorkflow(WorkflowId Id) : IRequest<ControlOutcome>;

/// <summary>Pauses one running or waiting job; the other jobs go on.</summary>
/// <param name="Id">The workflow.</param>
/// <param name="Job">The job index.</param>
public sealed record PauseJob(WorkflowId Id, int Job) : IRequest<ControlOutcome>;

/// <summary>Resumes one job that is paused, failed or not started, from its saved state.</summary>
/// <param name="Id">The workflow.</param>
/// <param name="Job">The job index.</param>
public sealed record ResumeJob(WorkflowId Id, int Job) : IRequest<ControlOutcome>;

/// <summary>Stops one job that has not finished and discards its partial work; the other jobs go on.</summary>
/// <param name="Id">The workflow.</param>
/// <param name="Job">The job index.</param>
public sealed record StopJob(WorkflowId Id, int Job) : IRequest<ControlOutcome>;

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
public sealed record GetWorkflow(WorkflowId Id) : IRequest<WorkflowView?>;

/// <summary>
///     Gets the entries of a workflow's log that come after the one a client already has, in file order. The result is
///     <see langword="null" /> when the workflow is unknown and empty when there is nothing newer. A client listens
///     to <see cref="WorkflowLogWritten" />, asks for the log, then drops the entries whose number it already has.
/// </summary>
/// <param name="Id">The workflow.</param>
/// <param name="After">The number of the last entry the client has; 0 asks for the whole log.</param>
public sealed record GetWorkflowLogs(WorkflowId Id, int After) : IRequest<IReadOnlyList<LogEntry>?>;
