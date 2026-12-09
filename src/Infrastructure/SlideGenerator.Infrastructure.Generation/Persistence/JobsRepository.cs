/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Generation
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
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using SlideGenerator.Application.Generation.Persistence;
using SlideGenerator.Domain.Documents.Workbooks;
using SlideGenerator.Domain.Generation.Jobs;
using SlideGenerator.Domain.Recipes;

namespace SlideGenerator.Infrastructure.Generation.Persistence;

/// <summary>
///     Buffered SQLite-backed implementation of <see cref="IJobsRepository" /> for the <c>Jobs</c> table —
///     the only table in the shared database that changes on every row/phase transition. Every field of
///     <see cref="JobSpecification" /> gets an explicit column; only the free-form nested lists
///     (<c>UsedColumns</c>/<c>TextInstructions</c>/<c>ImageInstructions</c>) are stored as named JSON
///     columns — see <see cref="GenerationDbContext" /> and its migrations for the schema.
/// </summary>
internal sealed class JobsRepository(IDbContextFactory<GenerationDbContext> factory, ILogger<JobsRepository> logger)
    : BufferedRepository<(string WorkflowId, int JobId), JobSnapshot>(logger), IJobsRepository
{
    /// <inheritdoc cref="IJobsRepository.Enqueue" />
    public void Enqueue(JobSnapshot snapshot)
    {
        Enqueue((snapshot.WorkflowId, snapshot.JobId), snapshot);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<JobSnapshot>> GetByWorkflowIdAsync(string workflowId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var rows = await db.Jobs.AsNoTracking().Where(r => r.WorkflowId == workflowId).OrderBy(r => r.JobId)
            .ToListAsync(ct).ConfigureAwait(false);
        return [.. rows.Select(FromRow)];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<JobSnapshot>> GetNonTerminalAsync(CancellationToken ct = default)
    {
        string[] active = [nameof(JobStatus.Pending), nameof(JobStatus.Running), nameof(JobStatus.Paused)];
        await using var db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var rows = await db.Jobs.AsNoTracking().Where(r => active.Contains(r.Status)).ToListAsync(ct)
            .ConfigureAwait(false);
        return [.. rows.Select(FromRow)];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<JobSnapshot>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var rows = await db.Jobs.AsNoTracking().OrderBy(r => r.WorkflowId).ThenBy(r => r.JobId).ToListAsync(ct)
            .ConfigureAwait(false);
        return [.. rows.Select(FromRow)];
    }

    /// <inheritdoc />
    public async Task DeleteByWorkflowIdAsync(string workflowId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);
        await db.Jobs.Where(r => r.WorkflowId == workflowId).ExecuteDeleteAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    protected override async Task UpsertBatchAsync(IReadOnlyList<JobSnapshot> batch, CancellationToken ct)
    {
        if (batch.Count == 0) return;
        await using var db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);
        await using var tx = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        // EF Core has no upsert, and "a finished job is never demoted" must hold in the statement itself.
        foreach (var r in batch.Select(ToRow))
        {
            await db.Database.ExecuteSqlAsync(
                $"""
                 INSERT INTO Jobs (
                     WorkflowId, JobId, Status, Phase, CurrentIndex,
                     WorkbookPath, WorksheetName, UsedColumnsJson,
                     RowFilterType, RowFilterStart, RowFilterEnd, RowFilterPartitionIndex, RowFilterPartitionCount,
                     TemplatePresentationPath, TemplateSlideIndex, TextInstructionsJson, ImageInstructionsJson,
                     OutputPath, Timestamp, TotalRows, AllowLocalPaths
                 ) VALUES (
                     {r.WorkflowId}, {r.JobId}, {r.Status}, {r.Phase}, {r.CurrentIndex},
                     {r.WorkbookPath}, {r.WorksheetName}, {r.UsedColumnsJson},
                     {r.RowFilterType}, {r.RowFilterStart}, {r.RowFilterEnd}, {r.RowFilterPartitionIndex}, {r.RowFilterPartitionCount},
                     {r.TemplatePresentationPath}, {r.TemplateSlideIndex}, {r.TextInstructionsJson}, {r.ImageInstructionsJson},
                     {r.OutputPath}, {r.Timestamp}, {r.TotalRows}, {r.AllowLocalPaths}
                 )
                 ON CONFLICT(WorkflowId, JobId) DO UPDATE SET
                     Status = excluded.Status, Phase = excluded.Phase, CurrentIndex = excluded.CurrentIndex,
                     OutputPath = excluded.OutputPath, Timestamp = excluded.Timestamp, TotalRows = excluded.TotalRows
                 WHERE Jobs.Status NOT IN ('Complete', 'Cancelled', 'Error')
                 """, ct).ConfigureAwait(false);
        }

        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    #region Row mapping

    private static JobRow ToRow(JobSnapshot r)
    {
        var spec = r.Specification;
        var rowFilterType = spec.RowFilter switch
        {
            null or AllRowFilter => null,
            IndexRangeFilter => "IndexRange",
            PartitionBlockFilter => "PartitionBlock",
            _ => throw new NotSupportedException($"Unsupported RowFilter type: {spec.RowFilter.GetType().Name}")
        };
        var (start, end) = spec.RowFilter is IndexRangeFilter irf ? (irf.Start, irf.End) : ((int?)null, (int?)null);
        var (pIdx, pCount) = spec.RowFilter is PartitionBlockFilter pbf
            ? (pbf.PartitionIndex, pbf.PartitionCount)
            : ((int?)null, (int?)null);

        return new JobRow
        {
            WorkflowId = r.WorkflowId,
            JobId = r.JobId,
            Status = r.JobStatus.ToString(),
            Phase = r.Phase.ToString(),
            CurrentIndex = r.CurrentIndex,
            WorkbookPath = spec.WorkbookPath,
            WorksheetName = spec.WorksheetName,
            UsedColumnsJson = spec.UsedColumns is null
                ? null
                : JsonSerializer.Serialize(spec.UsedColumns, JobSpecificationJson.Options),
            RowFilterType = rowFilterType,
            RowFilterStart = start,
            RowFilterEnd = end,
            RowFilterPartitionIndex = pIdx,
            RowFilterPartitionCount = pCount,
            TemplatePresentationPath = spec.TemplatePresentationPath,
            TemplateSlideIndex = spec.TemplateSlideIndex,
            TextInstructionsJson = JsonSerializer.Serialize(spec.TextInstructions, JobSpecificationJson.Options),
            ImageInstructionsJson = JsonSerializer.Serialize(spec.ImageInstructions, JobSpecificationJson.Options),
            OutputPath = spec.OutputPath,
            Timestamp = DbFormatUtc(r.Timestamp),
            TotalRows = r.TotalRows,
            AllowLocalPaths = spec.AllowLocalPaths
        };
    }

    private static JobSnapshot FromRow(JobRow row)
    {
        RowFilter? rowFilter = row.RowFilterType switch
        {
            "IndexRange" => new IndexRangeFilter(row.RowFilterStart!.Value, row.RowFilterEnd!.Value),
            "PartitionBlock" => new PartitionBlockFilter(row.RowFilterPartitionIndex!.Value,
                row.RowFilterPartitionCount!.Value),
            _ => null
        };

        var spec = new JobSpecification(
            row.WorkbookPath,
            row.WorksheetName,
            row.UsedColumnsJson is null
                ? null
                : JsonSerializer.Deserialize<IReadOnlySet<ColumnIdentifier>>(row.UsedColumnsJson,
                    JobSpecificationJson.Options),
            rowFilter,
            row.TemplatePresentationPath,
            row.TemplateSlideIndex,
            JsonSerializer.Deserialize<IReadOnlyList<TextInstruction>>(row.TextInstructionsJson,
                JobSpecificationJson.Options) ?? [],
            JsonSerializer.Deserialize<IReadOnlyList<ImageInstruction>>(row.ImageInstructionsJson,
                JobSpecificationJson.Options) ?? [],
            row.OutputPath,
            row.AllowLocalPaths);

        return new JobSnapshot(
            row.WorkflowId,
            row.JobId,
            Enum.Parse<JobStatus>(row.Status),
            Enum.Parse<JobPhase>(row.Phase),
            row.CurrentIndex,
            spec,
            DbParseUtc(row.Timestamp),
            row.TotalRows);
    }

    private static string DbFormatUtc(DateTimeOffset value)
    {
        return value.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
    }

    private static DateTimeOffset DbParseUtc(string value)
    {
        return DateTimeOffset.Parse(value, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
    }

    #endregion
}
