/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Generator
 * File: WorkflowsRepository.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Globalization;

using SlideGenerator.Application.Generation;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Domain.Generation.Jobs;
using SlideGenerator.Domain.Generation.Requests;
namespace SlideGenerator.Application.Generation.Persistence;

/// <summary>
///     Store for the <c>Workflows</c> table: one row per workflow (the execution of one <see cref="Request" />),
///     holding the request it came from, its log file and its lifecycle status. Rows are written once and only
///     their status changes afterwards, so — unlike <see cref="IJobsRepository" /> — nothing here is buffered.
/// </summary>
public interface IWorkflowsRepository
{
    /// <summary>Inserts a new workflow row.</summary>
    Task CreateAsync(WorkflowRecord record, CancellationToken ct = default);

    /// <summary>Gets the workflow row for <paramref name="workflowId" />, or <see langword="null" /> if absent.</summary>
    Task<WorkflowRecord?> GetAsync(string workflowId, CancellationToken ct = default);

    /// <summary>
    ///     Gets every workflow still <see cref="JobStatus.Pending" />, <see cref="JobStatus.Running" /> or
    ///     <see cref="JobStatus.Paused" /> — at startup, by definition crash leftovers to resume.
    /// </summary>
    Task<IReadOnlyList<WorkflowRecord>> GetNonTerminalAsync(CancellationToken ct = default);

    /// <summary>Updates the lifecycle status of <paramref name="workflowId" />.</summary>
    Task UpdateStatusAsync(string workflowId, JobStatus status, CancellationToken ct = default);

    /// <summary>Deletes the workflow row for <paramref name="workflowId" />.</summary>
    Task DeleteAsync(string workflowId, CancellationToken ct = default);
}
