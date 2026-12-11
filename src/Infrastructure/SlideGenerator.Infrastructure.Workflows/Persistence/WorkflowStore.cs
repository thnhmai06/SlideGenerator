/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Workflows
 * File: WorkflowStore.cs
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
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Infrastructure.Workflows.Persistence;

/// <summary>Stores workflows and jobs in SQLite. Job writes are buffered; everything else is written at once.</summary>
internal sealed class WorkflowStore(IDbContextFactory<WorkflowsDbContext> factory, ILogger<WorkflowStore> logger)
	: BufferedRepository<(WorkflowId Workflow, int Index), JobRecord>(logger), IWorkflowStore
{
	private static readonly string[] Terminal =
		[nameof(JobStatus.Complete), nameof(JobStatus.Failed), nameof(JobStatus.Cancelled), nameof(JobStatus.Skipped)];

	/// <inheritdoc />
	public async Task AddAsync(WorkflowRecord workflow, IReadOnlyList<JobRecord> jobs)
	{
		await using var db = await factory.CreateDbContextAsync().ConfigureAwait(false);
		await using var tx = await db.Database.BeginTransactionAsync().ConfigureAwait(false);
		db.Workflows.Add(ToRow(workflow));
		db.Jobs.AddRange(jobs.Select(ToRow));
		await db.SaveChangesAsync().ConfigureAwait(false);
		await tx.CommitAsync().ConfigureAwait(false);
	}

	/// <inheritdoc />
	public void Save(JobRecord job)
	{
		Enqueue((job.WorkflowId, job.Index), job);
	}

	/// <inheritdoc />
	public async Task SaveNowAsync(JobRecord job)
	{
		await using var db = await factory.CreateDbContextAsync().ConfigureAwait(false);
		await UpsertAsync(db, job, CancellationToken.None).ConfigureAwait(false);
	}

	/// <inheritdoc />
	public async Task SetStatusAsync(WorkflowId id, WorkflowStatus status, DateTimeOffset? finished)
	{
		var key = id.ToString();
		var statusText = status.ToString();
		var finishedText = finished is { } f ? FormatUtc(f) : null;
		await using var db = await factory.CreateDbContextAsync().ConfigureAwait(false);
		await db.Workflows.Where(w => w.Id == key)
			.ExecuteUpdateAsync(s =>
				s.SetProperty(w => w.Status, statusText).SetProperty(w => w.Finished, finishedText))
			.ConfigureAwait(false);
	}

	/// <inheritdoc />
	public async Task<IReadOnlyList<(WorkflowRecord Workflow, IReadOnlyList<JobRecord> Jobs)>> LoadAllAsync()
	{
		await using var db = await factory.CreateDbContextAsync().ConfigureAwait(false);
		var workflows = await db.Workflows.AsNoTracking().OrderBy(w => w.Created).ToListAsync().ConfigureAwait(false);
		var jobs = await db.Jobs.AsNoTracking().OrderBy(j => j.Index).ToListAsync().ConfigureAwait(false);
		var byWorkflow = jobs.ToLookup(j => j.WorkflowId);
		return
			[.. workflows.Select(w => (FromRow(w), (IReadOnlyList<JobRecord>)[.. byWorkflow[w.Id].Select(FromRow)]))];
	}

	/// <inheritdoc />
	public async Task DeleteAsync(WorkflowId id)
	{
		// The runtime deletes only once the run is idle, so after this flush no more saves for the id arrive.
		await FlushAsync().ConfigureAwait(false);
		var key = id.ToString();
		await using var db = await factory.CreateDbContextAsync().ConfigureAwait(false);
		await using var tx = await db.Database.BeginTransactionAsync().ConfigureAwait(false);
		await db.Jobs.Where(j => j.WorkflowId == key).ExecuteDeleteAsync().ConfigureAwait(false);
		await db.Workflows.Where(w => w.Id == key).ExecuteDeleteAsync().ConfigureAwait(false);
		await tx.CommitAsync().ConfigureAwait(false);
	}

	/// <inheritdoc />
	Task IWorkflowStore.FlushAsync()
	{
		return FlushAsync();
	}

	/// <inheritdoc />
	protected override async Task UpsertBatchAsync(IReadOnlyList<JobRecord> batch, CancellationToken ct)
	{
		await using var db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);
		await using var tx = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
		foreach (var job in batch) await UpsertAsync(db, job, ct).ConfigureAwait(false);
		await tx.CommitAsync(ct).ConfigureAwait(false);
	}

	// "A finished job is never demoted" holds in the UPDATE's own WHERE, so a concurrent writer cannot slip between.
	private static async Task UpsertAsync(WorkflowsDbContext db, JobRecord job, CancellationToken ct)
	{
		var r = ToRow(job);
		var updated = await db.Jobs
			.Where(j => j.WorkflowId == r.WorkflowId && j.Index == r.Index && !Terminal.Contains(j.Status))
			.ExecuteUpdateAsync(s => s
				.SetProperty(j => j.Status, r.Status)
				.SetProperty(j => j.State, r.State)
				.SetProperty(j => j.Updated, r.Updated), ct)
			.ConfigureAwait(false);
		if (updated > 0 || await db.Jobs.AnyAsync(j => j.WorkflowId == r.WorkflowId && j.Index == r.Index, ct)
			    .ConfigureAwait(false))
			return;

		db.Jobs.Add(r);
		await db.SaveChangesAsync(ct).ConfigureAwait(false);
		db.ChangeTracker.Clear();
	}

	#region Row mapping

	private static WorkflowRow ToRow(WorkflowRecord w)
	{
		return new WorkflowRow
		{
			Id = w.Id.ToString(), Kind = w.Kind, Name = w.Name, Input = w.Input, Status = w.Status.ToString(),
			Created = FormatUtc(w.Created), Finished = w.Finished is { } f ? FormatUtc(f) : null
		};
	}

	private static JobRow ToRow(JobRecord j)
	{
		return new JobRow
		{
			WorkflowId = j.WorkflowId.ToString(), Index = j.Index, Kind = j.Kind, Status = j.Status.ToString(),
			State = j.State, Updated = FormatUtc(j.Updated)
		};
	}

	private static WorkflowRecord FromRow(WorkflowRow r)
	{
		return new WorkflowRecord(new WorkflowId(Guid.Parse(r.Id)), r.Kind, r.Name, r.Input,
			Enum.Parse<WorkflowStatus>(r.Status), ParseUtc(r.Created),
			r.Finished is null ? null : ParseUtc(r.Finished));
	}

	private static JobRecord FromRow(JobRow r)
	{
		return new JobRecord(new WorkflowId(Guid.Parse(r.WorkflowId)), r.Index, r.Kind, Enum.Parse<JobStatus>(r.Status),
			r.State, ParseUtc(r.Updated));
	}

	private static string FormatUtc(DateTimeOffset value)
	{
		return value.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
	}

	private static DateTimeOffset ParseUtc(string value)
	{
		return DateTimeOffset.Parse(value, CultureInfo.InvariantCulture,
			DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
	}

	#endregion
}