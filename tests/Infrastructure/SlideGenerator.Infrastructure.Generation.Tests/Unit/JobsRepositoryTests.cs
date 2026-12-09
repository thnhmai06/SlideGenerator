/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Generator.Tests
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

using Xunit;

using SlideGenerator.Application.Generation;
using SlideGenerator.Application.Generation.Persistence;
using SlideGenerator.Domain.Documents.Workbooks;
using SlideGenerator.Domain.Generation.Jobs;
using SlideGenerator.Domain.Generation.Requests;
using SlideGenerator.Domain.Recipes;
using SlideGenerator.Infrastructure.Generation.Persistence;
using SlideGenerator.Infrastructure.Persistence;

namespace SlideGenerator.Infrastructure.Generation.Tests.Unit;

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
        DatabaseMigrator.Migrate(builder.ConnectionString);
        _repo = new JobsRepository(builder, NullLogger<JobsRepository>.Instance);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _anchor.Dispose();
    }

    private static JobSpecification Spec(RowFilter? rowFilter = null, bool allowLocalPaths = false)
    {
        return new JobSpecification(
            "wb.xlsx", "Sheet1", null, rowFilter, "template.pptx", 1,
            [new TextInstruction(new HashSet<string> { "{{Name}}" }, [new ColumnIdentifier("Name")])],
            [], "out.pptx", allowLocalPaths);
    }

    /// <summary>Verifies that a freshly enqueued and flushed job round-trips its resume state exactly.</summary>
    [Fact]
    public async Task EnqueueThenFlush_ThenGetByWorkflowId_RoundTripsJobSnapshot()
    {
        var record = new JobSnapshot("req1", 0, JobStatus.Running, JobPhase.FillingText, 3, Spec(),
            DateTimeOffset.UtcNow);
        _repo.Enqueue(record);
        await _repo.FlushAsync(TestContext.Current.CancellationToken);

        var jobs = await _repo.GetByWorkflowIdAsync("req1", TestContext.Current.CancellationToken);

        jobs.Should().ContainSingle();
        jobs[0].JobStatus.Should().Be(JobStatus.Running);
        jobs[0].Phase.Should().Be(JobPhase.FillingText);
        jobs[0].CurrentIndex.Should().Be(3);
        jobs[0].Specification.TextInstructions.Should().ContainSingle();
    }

    /// <summary>Verifies that an <see cref="IndexRangeFilter" /> round-trips via its explicit start/end columns.</summary>
    [Fact]
    public async Task EnqueueWithIndexRangeFilter_RoundTripsFilterBounds()
    {
        var record = new JobSnapshot("req2", 0, JobStatus.Pending, JobPhase.CreatingOutput, 0,
            Spec(new IndexRangeFilter(2, 5)), DateTimeOffset.UtcNow);
        _repo.Enqueue(record);
        await _repo.FlushAsync(TestContext.Current.CancellationToken);

        var jobs = await _repo.GetByWorkflowIdAsync("req2", TestContext.Current.CancellationToken);

        jobs[0].Specification.RowFilter.Should().BeOfType<IndexRangeFilter>()
            .Which.Should().BeEquivalentTo(new IndexRangeFilter(2, 5));
    }

    /// <summary>Verifies that a <see cref="PartitionBlockFilter" /> round-trips via its partition columns.</summary>
    [Fact]
    public async Task EnqueueWithPartitionBlockFilter_RoundTripsPartitionValues()
    {
        var record = new JobSnapshot("req3", 1, JobStatus.Paused, JobPhase.FillingImages, 4,
            Spec(new PartitionBlockFilter(1, 3)), DateTimeOffset.UtcNow);
        _repo.Enqueue(record);
        await _repo.FlushAsync(TestContext.Current.CancellationToken);

        var jobs = await _repo.GetByWorkflowIdAsync("req3", TestContext.Current.CancellationToken);

        jobs[0].Specification.RowFilter.Should().BeOfType<PartitionBlockFilter>()
            .Which.Should().BeEquivalentTo(new PartitionBlockFilter(1, 3));
    }

    /// <summary>Verifies that <c>GetNonTerminalAsync</c> excludes Complete/Canceled jobs.</summary>
    [Fact]
    public async Task GetNonTerminalAsync_ExcludesCompleteAndCancelled()
    {
        _repo.Enqueue(new JobSnapshot("req4", 0, JobStatus.Complete, JobPhase.Done, 5, Spec(), DateTimeOffset.UtcNow));
        _repo.Enqueue(new JobSnapshot("req4", 1, JobStatus.Running, JobPhase.FillingText, 1, Spec(),
            DateTimeOffset.UtcNow));
        await _repo.FlushAsync(TestContext.Current.CancellationToken);

        var nonTerminal = await _repo.GetNonTerminalAsync(TestContext.Current.CancellationToken);

        nonTerminal.Should().ContainSingle(j => j.JobId == 1);
    }

    /// <summary>Verifies that deleting a request removes every job row belonging to it.</summary>
    [Fact]
    public async Task DeleteByWorkflowIdAsync_RemovesAllJobsOfThatRequest()
    {
        _repo.Enqueue(new JobSnapshot("req5", 0, JobStatus.Complete, JobPhase.Done, 1, Spec(), DateTimeOffset.UtcNow));
        await _repo.FlushAsync(TestContext.Current.CancellationToken);

        await _repo.DeleteByWorkflowIdAsync("req5", TestContext.Current.CancellationToken);
        var jobs = await _repo.GetByWorkflowIdAsync("req5", TestContext.Current.CancellationToken);

        jobs.Should().BeEmpty();
    }

    /// <summary>Verifies that <see cref="JobSnapshot.TotalRows" /> round-trips through the
    ///     <c>TotalRows</c> column of the consolidated <c>001</c> migration (plan §3.5).</summary>
    [Fact]
    public async Task EnqueueWithTotalRows_RoundTripsTotalRows()
    {
        var record = new JobSnapshot("req6", 0, JobStatus.Running, JobPhase.CreatingSlides, 2, Spec(),
            DateTimeOffset.UtcNow, 42);
        _repo.Enqueue(record);
        await _repo.FlushAsync(TestContext.Current.CancellationToken);

        var jobs = await _repo.GetByWorkflowIdAsync("req6", TestContext.Current.CancellationToken);

        jobs[0].TotalRows.Should().Be(42);
    }

    /// <summary>Verifies that a snapshot with no <see cref="JobSnapshot.TotalRows" /> (the default) persists
    ///     and reads back as <see langword="null" /> rather than 0 or throwing.</summary>
    [Fact]
    public async Task EnqueueWithoutTotalRows_RoundTripsNull()
    {
        var record = new JobSnapshot("req7", 0, JobStatus.Pending, JobPhase.CreatingOutput, 0, Spec(),
            DateTimeOffset.UtcNow);
        _repo.Enqueue(record);
        await _repo.FlushAsync(TestContext.Current.CancellationToken);

        var jobs = await _repo.GetByWorkflowIdAsync("req7", TestContext.Current.CancellationToken);

        jobs[0].TotalRows.Should().BeNull();
    }

    /// <summary>
    ///     Verifies that <see cref="JobSpecification.AllowLocalPaths" /> — the request's local-path choice, resolved
    ///     into the job at spawn time — survives a flush and read-back on the <c>AllowLocalPaths</c> column.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Enqueue_AllowLocalPaths_RoundTripsTheFlag(bool allowLocalPaths)
    {
        var record = new JobSnapshot("req10", 0, JobStatus.Pending, JobPhase.CreatingOutput, 0,
            Spec(allowLocalPaths: allowLocalPaths), DateTimeOffset.UtcNow);
        _repo.Enqueue(record);
        await _repo.FlushAsync(TestContext.Current.CancellationToken);

        var jobs = await _repo.GetByWorkflowIdAsync("req10", TestContext.Current.CancellationToken);

        jobs.Should().ContainSingle();
        jobs[0].Specification.AllowLocalPaths.Should().Be(allowLocalPaths);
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
        _repo.Enqueue(new JobSnapshot("req8", 0, terminal, JobPhase.Done, 3, Spec(), DateTimeOffset.UtcNow));
        await _repo.FlushAsync(TestContext.Current.CancellationToken);

        _repo.Enqueue(new JobSnapshot("req8", 0, JobStatus.Running, JobPhase.FillingText, 5, Spec(),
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
        _repo.Enqueue(new JobSnapshot("req9", 0, JobStatus.Running, JobPhase.FillingText, 2, Spec(),
            DateTimeOffset.UtcNow));
        await _repo.FlushAsync(TestContext.Current.CancellationToken);

        _repo.Enqueue(new JobSnapshot("req9", 0, JobStatus.Complete, JobPhase.Done, 4, Spec(),
            DateTimeOffset.UtcNow));
        await _repo.FlushAsync(TestContext.Current.CancellationToken);

        var jobs = await _repo.GetByWorkflowIdAsync("req9", TestContext.Current.CancellationToken);

        jobs.Should().ContainSingle();
        jobs[0].JobStatus.Should().Be(JobStatus.Complete);
        jobs[0].Phase.Should().Be(JobPhase.Done);
        jobs[0].CurrentIndex.Should().Be(4);
    }
}