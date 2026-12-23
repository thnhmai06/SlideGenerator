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
using SlideFiller.Application.Workflows.Models;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Domain.Workflows.Workflows;

namespace SlideFiller.Application.Workflows.Messages;

/// <summary>Gets every run with its jobs.</summary>
public sealed record ListWorkflows : IRequest<IReadOnlyList<WorkflowView>>;

/// <summary>Pauses runs; answers in request order.</summary>
public sealed record PauseWorkflows(IReadOnlyList<WorkflowId> Ids) : IRequest<IReadOnlyList<Outcome>>;

/// <summary>Resumes runs; answers in request order.</summary>
public sealed record ResumeWorkflows(IReadOnlyList<WorkflowId> Ids) : IRequest<IReadOnlyList<Outcome>>;

/// <summary>Stops runs; answers in request order.</summary>
public sealed record StopWorkflows(IReadOnlyList<WorkflowId> Ids) : IRequest<IReadOnlyList<Outcome>>;

/// <summary>Deletes runs; answers in request order.</summary>
public sealed record DeleteWorkflows(IReadOnlyList<WorkflowId> Ids) : IRequest<IReadOnlyList<Outcome>>;

/// <summary>Moves runs to just before another one; <see langword="null" /> for the end.</summary>
public sealed record ReorderWorkflows(IReadOnlyList<WorkflowId> Ids, WorkflowId? Before) : IRequest<Outcome>;

/// <summary>Pauses jobs; answers in request order.</summary>
public sealed record PauseJobs(IReadOnlyList<JobRef> Jobs) : IRequest<IReadOnlyList<Outcome>>;

/// <summary>Resumes jobs; answers in request order.</summary>
public sealed record ResumeJobs(IReadOnlyList<JobRef> Jobs) : IRequest<IReadOnlyList<Outcome>>;

/// <summary>Stops jobs; answers in request order.</summary>
public sealed record StopJobs(IReadOnlyList<JobRef> Jobs) : IRequest<IReadOnlyList<Outcome>>;

/// <summary>Deletes jobs; answers in request order.</summary>
public sealed record DeleteJobs(IReadOnlyList<JobRef> Jobs) : IRequest<IReadOnlyList<Outcome>>;

/// <summary>Moves jobs of a run to just before another one; <see langword="null" /> for the end.</summary>
public sealed record ReorderJobs(WorkflowId Workflow, IReadOnlyList<JobId> Ids, JobId? Before) : IRequest<Outcome>;
