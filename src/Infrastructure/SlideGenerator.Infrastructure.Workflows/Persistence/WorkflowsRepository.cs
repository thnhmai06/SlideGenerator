/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Workflows
 * File: WorkflowsRepository.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SlideGenerator.Application.Workflows.Models;
using SlideGenerator.Application.Workflows.Persistence;
using SlideGenerator.Domain.Workflows;
using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Infrastructure.Workflows.Persistence;

/// <summary>SQLite-backed implementation of <see cref="IWorkflowsRepository" /> for the shared <c>Data.db</c>.</summary>
internal sealed class WorkflowsRepository(IDbContextFactory<WorkflowsDbContext> factory) : IWorkflowsRepository
{
	/// <inheritdoc />
	public async Task CreateAsync(WorkflowRecord record, CancellationToken ct = default)
	{
		await using var db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);
		db.Workflows.Add(new WorkflowRow
		{
			WorkflowId = record.WorkflowId,
			Name = record.Name,
			Properties = record.Properties,
			LogPath = record.LogPath,
			CreatedAt = DbFormatUtc(record.CreatedAt),
			Status = record.Status.ToString()
		});
		await db.SaveChangesAsync(ct).ConfigureAwait(false);
	}

	/// <inheritdoc />
	public async Task<WorkflowRecord?> GetAsync(string workflowId, CancellationToken ct = default)
	{
		await using var db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);
		var row = await db.Workflows.AsNoTracking().SingleOrDefaultAsync(r => r.WorkflowId == workflowId, ct)
			.ConfigureAwait(false);
		return row is null ? null : FromRow(row);
	}

	/// <inheritdoc />
	public async Task<IReadOnlyList<WorkflowRecord>> GetNonTerminalAsync(CancellationToken ct = default)
	{
		string[] active =
			[nameof(WorkflowStatus.Pending), nameof(WorkflowStatus.Running), nameof(WorkflowStatus.Paused)];
		await using var db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);
		var rows = await db.Workflows.AsNoTracking().Where(r => active.Contains(r.Status)).ToListAsync(ct)
			.ConfigureAwait(false);
		return [.. rows.Select(FromRow)];
	}

	/// <inheritdoc />
	public async Task UpdateStatusAsync(string workflowId, WorkflowStatus status, CancellationToken ct = default)
	{
		var value = status.ToString();
		await using var db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);
		await db.Workflows.Where(r => r.WorkflowId == workflowId)
			.ExecuteUpdateAsync(u => u.SetProperty(r => r.Status, value), ct).ConfigureAwait(false);
	}

	/// <inheritdoc />
	public async Task DeleteAsync(string workflowId, CancellationToken ct = default)
	{
		await using var db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);
		await db.Workflows.Where(r => r.WorkflowId == workflowId).ExecuteDeleteAsync(ct).ConfigureAwait(false);
	}

	#region Row mapping

	private static WorkflowRecord FromRow(WorkflowRow row)
	{
		return new WorkflowRecord(
			row.WorkflowId,
			row.Name,
			row.Properties,
			row.LogPath,
			DbParseUtc(row.CreatedAt),
			Enum.Parse<WorkflowStatus>(row.Status));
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