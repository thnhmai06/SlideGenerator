/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows.Tests
 * File: WorkflowStoreTests.cs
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
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Domain.Workflows.Workflows;
using SlideFiller.Infrastructure.Workflows.Persistence;
using Xunit;

namespace SlideFiller.Infrastructure.Workflows.Tests.Unit;

/// <summary>Tests of <see cref="WorkflowStore" /> against a real SQLite file.</summary>
public sealed class WorkflowStoreTests : IAsyncLifetime
{
	private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
	private readonly SqliteConnectionStringBuilder _builder;
	private readonly string _file = Path.Combine(Path.GetTempPath(), $"wf_{Guid.NewGuid():N}.db");
	private WorkflowStore _store = null!;

	/// <summary>Creates the test database.</summary>
	public WorkflowStoreTests()
	{
		_builder = new SqliteConnectionStringBuilder { DataSource = _file, Pooling = false };
	}

	/// <inheritdoc />
	public ValueTask InitializeAsync()
	{
		WorkflowsDbContext.Migrate(_builder);
		_store = new WorkflowStore(WorkflowsDbContext.CreateFactory(_builder), NullLogger<WorkflowStore>.Instance);
		return ValueTask.CompletedTask;
	}

	/// <inheritdoc />
	public async ValueTask DisposeAsync()
	{
		await _store.DisposeAsync();
		SqliteConnection.ClearAllPools();
		foreach (var f in Directory.GetFiles(Path.GetDirectoryName(_file)!, Path.GetFileName(_file) + "*"))
			File.Delete(f);
	}

	private static WorkflowRecord NewWorkflow(DateTimeOffset? created = null)
	{
		return new WorkflowRecord(WorkflowId.New(), "generate", "name", "{\"a\":1}", WorkflowStatus.Pending,
			created ?? Now, null);
	}

	private static JobRecord Job(WorkflowId id, int index, JobStatus status, string state = "{}")
	{
		return new JobRecord(id, index, "row", status, state, Now);
	}

	/// <summary>Workflow and jobs written by AddAsync come back from LoadAllAsync with jobs ordered by Index.</summary>
	[Fact]
	public async Task LoadAllAsync_AfterAdd_ReturnsWorkflowWithJobsOrderedByIndex()
	{
		var wf = NewWorkflow();
		await _store.AddAsync(wf, [
			Job(wf.Id, 2, JobStatus.Pending), Job(wf.Id, 0, JobStatus.Pending),
			Job(wf.Id, 1, JobStatus.Running, "{\"x\":1}")
		]);

		var all = await _store.LoadAllAsync();

		all.Should().ContainSingle();
		all[0].Workflow.Should().Be(wf);
		all[0].Jobs.Select(j => j.Index).Should().Equal(0, 1, 2);
		all[0].Jobs[1].Should().Be(Job(wf.Id, 1, JobStatus.Running, "{\"x\":1}"));
	}

	/// <summary>A queued write reaches the database on flush and keeps only the last value per job.</summary>
	[Fact]
	public async Task Save_SameJobTwice_FlushWritesLastValue()
	{
		var wf = NewWorkflow();
		await _store.AddAsync(wf, [Job(wf.Id, 0, JobStatus.Pending)]);
		_store.Save(Job(wf.Id, 0, JobStatus.Running, "1"));
		_store.Save(Job(wf.Id, 0, JobStatus.Running, "2"));

		await ((IWorkflowStore)_store).FlushAsync();

		(await _store.LoadAllAsync())[0].Jobs[0].State.Should().Be("2");
	}

	/// <summary>A job the store does not hold yet is added by a direct save.</summary>
	[Fact]
	public async Task SaveNowAsync_UnknownJob_AddsIt()
	{
		var wf = NewWorkflow();
		await _store.AddAsync(wf, []);

		await _store.SaveNowAsync(Job(wf.Id, 0, JobStatus.Running, "first"));

		var job = (await _store.LoadAllAsync()).Single().Jobs.Single();
		job.Status.Should().Be(JobStatus.Running);
		job.State.Should().Be("first");
	}

	/// <summary>A late buffered write never demotes a job that already reached a terminal status.</summary>
	[Theory]
	[InlineData(JobStatus.Complete)]
	[InlineData(JobStatus.Cancelled)]
	[InlineData(JobStatus.Skipped)]
	public async Task Save_OverTerminalJob_DoesNotDemote(JobStatus terminal)
	{
		var wf = NewWorkflow();
		await _store.AddAsync(wf, [Job(wf.Id, 0, terminal, "final")]);
		_store.Save(Job(wf.Id, 0, JobStatus.Running, "late"));

		await ((IWorkflowStore)_store).FlushAsync();

		var job = (await _store.LoadAllAsync())[0].Jobs[0];
		job.Status.Should().Be(terminal);
		job.State.Should().Be("final");
	}

	/// <summary>SaveNowAsync writes at once, allows Paused and Failed to Running, and still refuses to demote a terminal job.</summary>
	[Fact]
	public async Task SaveNowAsync_ResumedJob_WritesButTerminalIsKept()
	{
		var wf = NewWorkflow();
		await _store.AddAsync(wf,
			[Job(wf.Id, 0, JobStatus.Paused), Job(wf.Id, 1, JobStatus.Complete), Job(wf.Id, 2, JobStatus.Failed)]);

		await _store.SaveNowAsync(Job(wf.Id, 0, JobStatus.Running));
		await _store.SaveNowAsync(Job(wf.Id, 1, JobStatus.Running));
		await _store.SaveNowAsync(Job(wf.Id, 2, JobStatus.Running));

		var jobs = (await _store.LoadAllAsync())[0].Jobs;
		jobs[0].Status.Should().Be(JobStatus.Running);
		jobs[1].Status.Should().Be(JobStatus.Complete);
		jobs[2].Status.Should().Be(JobStatus.Running);
	}

	/// <summary>SetStatusAsync updates the status and finish time of the workflow.</summary>
	[Fact]
	public async Task SetStatusAsync_WithFinished_UpdatesWorkflow()
	{
		var wf = NewWorkflow();
		await _store.AddAsync(wf, []);

		await _store.SetStatusAsync(wf.Id, WorkflowStatus.Complete, Now.AddMinutes(1));

		var stored = (await _store.LoadAllAsync())[0].Workflow;
		stored.Status.Should().Be(WorkflowStatus.Complete);
		stored.Finished.Should().Be(Now.AddMinutes(1));
	}

	/// <summary>DeleteAsync removes the workflow and its jobs but leaves other workflows alone.</summary>
	[Fact]
	public async Task DeleteAsync_RemovesWorkflowAndJobsOnly()
	{
		var a = NewWorkflow();
		var b = NewWorkflow(Now.AddSeconds(1));
		await _store.AddAsync(a, [Job(a.Id, 0, JobStatus.Pending)]);
		await _store.AddAsync(b, [Job(b.Id, 0, JobStatus.Pending)]);

		await _store.DeleteAsync(a.Id);

		var all = await _store.LoadAllAsync();
		all.Should().ContainSingle();
		all[0].Workflow.Id.Should().Be(b.Id);
		all[0].Jobs.Should().ContainSingle();
	}

	/// <summary>A buffered save queued before a delete does not bring the deleted workflow's job back.</summary>
	[Fact]
	public async Task DeleteAsync_WithBufferedSave_LeavesNoJobRows()
	{
		var wf = NewWorkflow();
		await _store.AddAsync(wf, [Job(wf.Id, 0, JobStatus.Pending)]);
		_store.Save(Job(wf.Id, 0, JobStatus.Running, "1"));

		await _store.DeleteAsync(wf.Id);
		await ((IWorkflowStore)_store).FlushAsync();

		(await _store.LoadAllAsync()).Should().BeEmpty();
		await using var db = await WorkflowsDbContext.CreateFactory(_builder).CreateDbContextAsync(TestContext.Current.CancellationToken);
		db.Jobs.Where(j => j.WorkflowId == wf.Id.ToString()).Should().BeEmpty();
	}
}