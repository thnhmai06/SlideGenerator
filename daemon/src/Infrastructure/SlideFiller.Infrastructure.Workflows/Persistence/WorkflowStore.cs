/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows
 * File: WorkflowStore.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Shared;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Domain.Workflows.Workflows;

namespace SlideFiller.Infrastructure.Workflows.Persistence;

/// <summary>
///     The EF Core <see cref="IWorkflowStore" />. Saves are coalesced per row, the last one wins, and only ever update a
///     row, so a late write cannot bring back a deleted one.
/// </summary>
internal sealed class WorkflowStore(IDbContextFactory<WorkflowsDbContext> factory, ILogger<WorkflowStore> logger)
	: BufferedRepository<(string Workflow, string? Job), object>(logger), IWorkflowStore
{
	public Task AddAsync(WorkflowRecord workflow, IReadOnlyList<JobRecord> jobs)
	{
		var key = Naming.Key(workflow.Name);
		return ForgetAsync(item => item.Workflow == key, async () =>
		{
			await using var db = await factory.CreateDbContextAsync().ConfigureAwait(false);
			await using var tx = await db.Database.BeginTransactionAsync().ConfigureAwait(false);
			// Rows of a run of this name that could not be read give way.
			await DeleteRowsAsync(db, key).ConfigureAwait(false);
			db.Workflows.Add(ToRow(workflow));
			db.Jobs.AddRange(jobs.Select(ToRow));
			await db.SaveChangesAsync().ConfigureAwait(false);
			await tx.CommitAsync().ConfigureAwait(false);
		});
	}

	public void Save(WorkflowRecord workflow)
	{
		Enqueue((Naming.Key(workflow.Name), null), workflow);
	}

	public void Save(JobRecord job)
	{
		Enqueue((Naming.Key(job.Workflow), Naming.Key(job.Name)), job);
	}

	public Task SaveNowAsync(JobRecord job)
	{
		Save(job);
		// The caller may hold a lock, and SQLite writes on the calling thread.
		return Task.Run(() => FlushAsync());
	}

	public Task DeleteAsync(string workflow)
	{
		var key = Naming.Key(workflow);
		return ForgetAsync(item => item.Workflow == key, async () =>
		{
			await using var db = await factory.CreateDbContextAsync().ConfigureAwait(false);
			await using var tx = await db.Database.BeginTransactionAsync().ConfigureAwait(false);
			await DeleteRowsAsync(db, key).ConfigureAwait(false);
			await tx.CommitAsync().ConfigureAwait(false);
		});
	}

	public Task DeleteJobsAsync(string workflow, IReadOnlyList<string> jobs)
	{
		var key = Naming.Key(workflow);
		var keys = jobs.Select(Naming.Key).ToList();
		return ForgetAsync(item => item.Workflow == key && keys.Contains(item.Job!), async () =>
		{
			await using var db = await factory.CreateDbContextAsync().ConfigureAwait(false);
			await db.Jobs.Where(j => j.Workflow == key && keys.Contains(j.Key)).ExecuteDeleteAsync()
				.ConfigureAwait(false);
		});
	}

	private static async Task DeleteRowsAsync(WorkflowsDbContext db, string key)
	{
		await db.Jobs.Where(j => j.Workflow == key).ExecuteDeleteAsync().ConfigureAwait(false);
		await db.Workflows.Where(w => w.Key == key).ExecuteDeleteAsync().ConfigureAwait(false);
	}

	public async Task<IReadOnlyList<(WorkflowRecord Workflow, IReadOnlyList<JobRecord> Jobs)>> LoadAllAsync(
		Action<string>? unreadable = null)
	{
		await using var db = await factory.CreateDbContextAsync().ConfigureAwait(false);
		var workflows = await db.Workflows.AsNoTracking().ToListAsync().ConfigureAwait(false);
		var jobs = await db.Jobs.AsNoTracking().OrderBy(j => j.Order).ToListAsync().ConfigureAwait(false);
		var byWorkflow = jobs.ToLookup(j => j.Workflow);
		var runs = new List<(WorkflowRecord, IReadOnlyList<JobRecord>)>();
		foreach (var w in workflows)
			try
			{
				runs.Add((FromRow(w), [.. byWorkflow[w.Key].Select(job => FromRow(job, w.Name))]));
			}
			catch (Exception ex) when (ex is FormatException or ArgumentException or OverflowException)
			{
				logger.LogError(ex, "A stored row of workflow {Name} could not be read; the workflow was skipped.",
					w.Name);
				unreadable?.Invoke(w.Name);
			}

		return runs;
	}

	Task IWorkflowStore.FlushAsync()
	{
		return FlushAsync();
	}

	protected override async Task UpsertBatchAsync(IReadOnlyList<object> batch, CancellationToken ct)
	{
		await using var db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);
		await using var tx = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
		foreach (var record in batch)
			await (record switch
			{
				JobRecord job => UpdateAsync(db, ToRow(job), ct),
				_ => UpdateAsync(db, ToRow((WorkflowRecord)record), ct)
			}).ConfigureAwait(false);
		await tx.CommitAsync(ct).ConfigureAwait(false);
	}

	private static Task UpdateAsync(WorkflowsDbContext db, JobRow r, CancellationToken ct)
	{
		return db.Jobs.Where(j => j.Workflow == r.Workflow && j.Key == r.Key)
			.ExecuteUpdateAsync(s => s
				.SetProperty(j => j.Status, r.Status)
				.SetProperty(j => j.Order, r.Order)
				.SetProperty(j => j.Attempt, r.Attempt)
				.SetProperty(j => j.Warnings, r.Warnings)
				.SetProperty(j => j.Finished, r.Finished)
				.SetProperty(j => j.Error, r.Error)
				.SetProperty(j => j.State, r.State)
				.SetProperty(j => j.Updated, r.Updated), ct);
	}

	private static Task UpdateAsync(WorkflowsDbContext db, WorkflowRow r, CancellationToken ct)
	{
		return db.Workflows.Where(w => w.Key == r.Key)
			.ExecuteUpdateAsync(s => s
				.SetProperty(w => w.Order, r.Order)
				.SetProperty(w => w.Attempt, r.Attempt)
				.SetProperty(w => w.Finished, r.Finished), ct);
	}

	#region Row mapping

	private static WorkflowRow ToRow(WorkflowRecord w)
	{
		return new WorkflowRow
		{
			Key = Naming.Key(w.Name), Name = w.Name, Kind = w.Kind, Input = w.Input, Order = w.Order, Attempt = w.Attempt,
			Created = FormatUtc(w.Created), Finished = w.Finished is { } f ? FormatUtc(f) : null
		};
	}

	private static JobRow ToRow(JobRecord j)
	{
		return new JobRow
		{
			Workflow = Naming.Key(j.Workflow), Key = Naming.Key(j.Name), Name = j.Name, Kind = j.Kind, Status = j.Status.ToString(),
			Order = j.Order, Attempt = j.Attempt, Warnings = j.Warnings,
			Finished = j.Finished is { } f ? FormatUtc(f) : null, Error = j.Error, State = j.State,
			Updated = FormatUtc(j.Updated)
		};
	}

	private static WorkflowRecord FromRow(WorkflowRow r)
	{
		return new WorkflowRecord(r.Name, r.Kind, r.Input, r.Order, r.Attempt,
			ParseUtc(r.Created), r.Finished is null ? null : ParseUtc(r.Finished));
	}

	private static JobRecord FromRow(JobRow r, string workflow)
	{
		return new JobRecord(workflow, r.Name, r.Kind,
			Enum.Parse<Status>(r.Status), r.Order, r.Attempt, r.Warnings,
			r.Finished is null ? null : ParseUtc(r.Finished), r.Error, r.State, ParseUtc(r.Updated));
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
