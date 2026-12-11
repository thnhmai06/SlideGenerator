/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Workflows
 * File: JobsRepository.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SlideGenerator.Application.Workflows.Persistence;
using SlideGenerator.Domain.Workflows;
using SlideGenerator.Domain.Workflows.Jobs;

namespace SlideGenerator.Infrastructure.Workflows.Persistence;

/// <summary>
///     Buffered SQLite-backed implementation of <see cref="IJobsRepository" /> for the <c>Jobs</c> table —
///     the only table in the shared database that changes on every row/phase transition. Every field of
///     <see cref="OutputPlan" /> gets an explicit column; only the free-form nested lists
///     (<c>UsedColumns</c>/<c>TextInstructions</c>/<c>ImageInstructions</c>) are stored as named JSON
///     columns — see <see cref="WorkflowsDbContext" /> and its migrations for the schema.
/// </summary>
internal sealed class JobsRepository(IDbContextFactory<WorkflowsDbContext> factory, ILogger<JobsRepository> logger)
	: BufferedRepository<(string WorkflowId, int JobId), JobSnapshot>(logger), IJobsRepository
{
	/// <inheritdoc cref="IJobsRepository.Enqueue" />
	public void Enqueue(JobSnapshot snapshot)
	{
		Enqueue((snapshot.WorkflowId, snapshot.JobId), snapshot);
	}

	/// <inheritdoc />
	public async Task<IReadOnlyList<JobSnapshot>> GetByWorkflowIdAsync(string workflowId,
		CancellationToken ct = default)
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
			await db.Database.ExecuteSqlAsync(
				$"""
				 INSERT INTO Jobs (
				     WorkflowId, JobId, Status, Phase, CurrentIndex, TotalRows, Payload, Resource, Timestamp
				 ) VALUES (
				     {r.WorkflowId}, {r.JobId}, {r.Status}, {r.Phase}, {r.CurrentIndex}, {r.TotalRows},
				     {r.Payload}, {r.Resource}, {r.Timestamp}
				 )
				 ON CONFLICT(WorkflowId, JobId) DO UPDATE SET
				     Status = excluded.Status, Phase = excluded.Phase, CurrentIndex = excluded.CurrentIndex,
				     Timestamp = excluded.Timestamp, TotalRows = excluded.TotalRows
				 WHERE Jobs.Status NOT IN ('Complete', 'Cancelled', 'Error')
				 """, ct).ConfigureAwait(false);

		await tx.CommitAsync(ct).ConfigureAwait(false);
	}

	#region Row mapping

	private static JobRow ToRow(JobSnapshot r)
	{
		return new JobRow
		{
			WorkflowId = r.WorkflowId,
			JobId = r.JobId,
			Status = r.JobStatus.ToString(),
			Phase = r.Phase,
			CurrentIndex = r.CurrentIndex,
			TotalRows = r.TotalRows,
			Payload = r.Payload,
			Resource = r.Resource,
			Timestamp = DbFormatUtc(r.Timestamp)
		};
	}

	private static JobSnapshot FromRow(JobRow row)
	{
		return new JobSnapshot(row.WorkflowId, row.JobId, Enum.Parse<JobStatus>(row.Status), row.Phase,
			row.CurrentIndex, row.Payload, row.Resource, DbParseUtc(row.Timestamp), row.TotalRows);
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