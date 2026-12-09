/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Generator
 * File: JobsRepository.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;

using SlideGenerator.Application.Generation;
using SlideGenerator.Domain.Documents.Workbooks;
using SlideGenerator.Domain.Generation.Jobs;
using SlideGenerator.Domain.Generation.Requests;
using SlideGenerator.Domain.Recipes;
namespace SlideGenerator.Application.Generation.Persistence;

/// <summary>
///     Buffered current-state store for the <c>Jobs</c> table — the only frequently-changing table left
///     (Requests are write-once, Recipes barely change). Writers call <see cref="Enqueue" /> as often as
///     they like; a background loop coalesces and flushes to SQLite roughly once per second.
/// </summary>
public interface IJobsRepository
{
    /// <summary>
    ///     Marks <paramref name="snapshot" /> dirty for the next flush — last write for a given key wins.
    ///     A job row that already reached a terminal status (Complete, Cancelled, Error) is never overwritten by a
    ///     later snapshot.
    /// </summary>
    void Enqueue(JobSnapshot snapshot);

    /// <summary>Flushes every dirty record to storage immediately, bypassing the ~1s tick.</summary>
    Task FlushAsync(CancellationToken ct = default);

    /// <summary>Raised after each successful flush with the batch that was just persisted.</summary>
    event Action<IReadOnlyList<JobSnapshot>>? Flushed;

    /// <summary>Gets every job belonging to <paramref name="workflowId" />, ordered by job id.</summary>
    Task<IReadOnlyList<JobSnapshot>> GetByWorkflowIdAsync(string workflowId, CancellationToken ct = default);

    /// <summary>Gets every job across all requests whose status is not yet terminal (for crash recovery).</summary>
    Task<IReadOnlyList<JobSnapshot>> GetNonTerminalAsync(CancellationToken ct = default);

    /// <summary>Gets every job row across every request, regardless of status (for request-group listing).</summary>
    Task<IReadOnlyList<JobSnapshot>> GetAllAsync(CancellationToken ct = default);

    /// <summary>Deletes every job row belonging to <paramref name="workflowId" />.</summary>
    Task DeleteByWorkflowIdAsync(string workflowId, CancellationToken ct = default);
}
