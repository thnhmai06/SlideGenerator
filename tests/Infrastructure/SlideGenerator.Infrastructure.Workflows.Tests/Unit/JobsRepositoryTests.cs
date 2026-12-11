/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Workflows.Tests
 * File: JobsRepositoryTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using SlideGenerator.Application.Recipes.Logic;
using SlideGenerator.Domain.Recipes;
using SlideGenerator.Domain.Workflows;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Infrastructure.Workflows.Persistence;
using Xunit;

namespace SlideGenerator.Infrastructure.Workflows.Tests.Unit;

/// <summary>
///     Unit tests for <see cref="JobsRepository" />, verifying that a <see cref="JobSnapshot" /> — including
///     its <see cref="RowFilter" /> variants and instruction lists — round-trips through SQLite via an
///     in-memory shared-cache database.
/// </summary>
public sealed class JobsRepositoryTests : IDisposable
{
	private readonly SqliteConnection _anchor;
	private readonly JobsRepository _repo;

	/// <summary>
	///     Sets up a shared-cache in-memory SQLite database. The anchor connection keeps the
	///     in-memory database alive across all short-lived per-operation connections.
	/// </summary>
	public JobsRepositoryTests()
	{
		var builder = new SqliteConnectionStringBuilder
		{
			DataSource = $"memory_{Guid.NewGuid():N}",
			Mode = SqliteOpenMode.Memory,
			Cache = SqliteCacheMode.Shared
		};
		_anchor = new SqliteConnection(builder.ConnectionString);
		_anchor.Open();
		WorkflowsDbContext.Migrate(builder);
		_repo = new JobsRepository(WorkflowsDbContext.CreateFactory(builder), NullLogger<JobsRepository>.Instance);
	}

	/// <inheritdoc />
	public void Dispose()
	{
		_anchor.Dispose();
	}

	/// <summary>Verifies that <c>GetNonTerminalAsync</c> excludes Complete/Canceled jobs.</summary>
	[Fact]
	public async Task GetNonTerminalAsync_ExcludesCompleteAndCancelled()
	{
		_repo.Enqueue(new JobSnapshot("req4", 0, JobStatus.Complete, GenerationPhase.Done, 5, "payload", "out.pptx",
			DateTimeOffset.UtcNow));
		_repo.Enqueue(new JobSnapshot("req4", 1, JobStatus.Running, GenerationPhase.Generating, 1, "payload",
			"out.pptx",
			DateTimeOffset.UtcNow));
		await _repo.FlushAsync(TestContext.Current.CancellationToken);

		var nonTerminal = await _repo.GetNonTerminalAsync(TestContext.Current.CancellationToken);

		nonTerminal.Should().ContainSingle(j => j.JobId == 1);
	}

	/// <summary>Verifies that deleting a request removes every job row belonging to it.</summary>
	[Fact]
	public async Task DeleteByWorkflowIdAsync_RemovesAllJobsOfThatRequest()
	{
		_repo.Enqueue(new JobSnapshot("req5", 0, JobStatus.Complete, GenerationPhase.Done, 1, "payload", "out.pptx",
			DateTimeOffset.UtcNow));
		await _repo.FlushAsync(TestContext.Current.CancellationToken);

		await _repo.DeleteByWorkflowIdAsync("req5", TestContext.Current.CancellationToken);
		var jobs = await _repo.GetByWorkflowIdAsync("req5", TestContext.Current.CancellationToken);

		jobs.Should().BeEmpty();
	}

	/// <summary>
	///     Verifies that <see cref="JobSnapshot.TotalRows" /> round-trips through the
	///     <c>TotalRows</c> column of the consolidated <c>001</c> migration (plan §3.5).
	/// </summary>
	[Fact]
	public async Task EnqueueWithTotalRows_RoundTripsTotalRows()
	{
		var record = new JobSnapshot("req6", 0, JobStatus.Running, GenerationPhase.Generating, 2, "payload", "out.pptx",
			DateTimeOffset.UtcNow, 42);
		_repo.Enqueue(record);
		await _repo.FlushAsync(TestContext.Current.CancellationToken);

		var jobs = await _repo.GetByWorkflowIdAsync("req6", TestContext.Current.CancellationToken);

		jobs[0].TotalRows.Should().Be(42);
	}

	/// <summary>
	///     Verifies that a snapshot with no <see cref="JobSnapshot.TotalRows" /> (the default) persists
	///     and reads back as <see langword="null" /> rather than 0 or throwing.
	/// </summary>
	[Fact]
	public async Task EnqueueWithoutTotalRows_RoundTripsNull()
	{
		var record = new JobSnapshot("req7", 0, JobStatus.Pending, GenerationPhase.CreatingOutput, 0, "payload",
			"out.pptx",
			DateTimeOffset.UtcNow);
		_repo.Enqueue(record);
		await _repo.FlushAsync(TestContext.Current.CancellationToken);

		var jobs = await _repo.GetByWorkflowIdAsync("req7", TestContext.Current.CancellationToken);

		jobs[0].TotalRows.Should().BeNull();
	}

	/// <summary>
	///     Verifies that a late Running snapshot cannot overwrite a row that already reached a terminal status —
	///     a buffered flush that lands after the job finished must not rewind it.
	/// </summary>
	[Theory]
	[InlineData(JobStatus.Complete)]
	[InlineData(JobStatus.Cancelled)]
	[InlineData(JobStatus.Error)]
	public async Task Enqueue_RunningSnapshotAfterTerminalRow_LeavesTheTerminalRowUnchanged(JobStatus terminal)
	{
		_repo.Enqueue(new JobSnapshot("req8", 0, terminal, GenerationPhase.Done, 3, "payload", "out.pptx",
			DateTimeOffset.UtcNow));
		await _repo.FlushAsync(TestContext.Current.CancellationToken);

		_repo.Enqueue(new JobSnapshot("req8", 0, JobStatus.Running, GenerationPhase.Generating, 5, "payload",
			"out.pptx",
			DateTimeOffset.UtcNow));
		await _repo.FlushAsync(TestContext.Current.CancellationToken);

		var jobs = await _repo.GetByWorkflowIdAsync("req8", TestContext.Current.CancellationToken);

		jobs.Should().ContainSingle();
		jobs[0].JobStatus.Should().Be(terminal);
		jobs[0].CurrentIndex.Should().Be(3);
	}

	/// <summary>Verifies that a non-terminal row still updates normally, including to a terminal status.</summary>
	[Fact]
	public async Task Enqueue_RunningThenComplete_UpdatesTheRow()
	{
		_repo.Enqueue(new JobSnapshot("req9", 0, JobStatus.Running, GenerationPhase.Generating, 2, "payload",
			"out.pptx",
			DateTimeOffset.UtcNow));
		await _repo.FlushAsync(TestContext.Current.CancellationToken);

		_repo.Enqueue(new JobSnapshot("req9", 0, JobStatus.Complete, GenerationPhase.Done, 4, "payload", "out.pptx",
			DateTimeOffset.UtcNow));
		await _repo.FlushAsync(TestContext.Current.CancellationToken);

		var jobs = await _repo.GetByWorkflowIdAsync("req9", TestContext.Current.CancellationToken);

		jobs.Should().ContainSingle();
		jobs[0].JobStatus.Should().Be(JobStatus.Complete);
		jobs[0].Phase.Should().Be(GenerationPhase.Done);
		jobs[0].CurrentIndex.Should().Be(4);
	}
}