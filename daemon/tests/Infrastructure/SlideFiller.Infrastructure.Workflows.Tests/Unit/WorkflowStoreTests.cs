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
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Domain.Workflows.Workflows;
using SlideFiller.Infrastructure.Workflows.Persistence;
using Xunit;
using System.Text;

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

	private static WorkflowRecord Run()
	{
		return new WorkflowRecord("name", "generation", "{\"a\":1}", 1, 1, Now, null);
	}

	private static JobRecord Job(string run, long order, Status status = Status.Pending)
	{
		return new JobRecord(run, $"j{order}", "row", status, order, 1, 0, null, null, "{}", Now);
	}

	/// <summary>What was added comes back whole, the jobs in queue order.</summary>
	[Fact]
	public async Task Add_ThenLoad_ReturnsEveryField()
	{
		var run = Run() with { Finished = Now, Order = null, Attempt = 3 };
		var second = Job(run.Name, 2);
		var first = Job(run.Name, 1, Status.Failed) with
		{
			Attempt = 2, Warnings = 4, Finished = Now, Error = "{\"type\":\"x\"}", State = "{\"x\":1}"
		};

		await _store.AddAsync(run, [second, first]);
		var (stored, jobs) = (await _store.LoadAllAsync()).Should().ContainSingle().Subject;

		stored.Should().Be(run);
		jobs.Should().Equal(first, second);
	}

	/// <summary>A row that cannot be read leaves out its run only, and a new run of that name replaces it.</summary>
	[Theory]
	[InlineData("Status")]
	[InlineData("Updated")]
	[InlineData("Created")]
	public async Task Load_UnreadableRow_SkipsThatRunUntilItIsReplaced(string column)
	{
		var good = Run() with { Name = "good" };
		await _store.AddAsync(good, [Job(good.Name, 1)]);
		await _store.AddAsync(Run(), [Job("name", 1)]);
		await using (var db = WorkflowsDbContext.CreateFactory(_builder).CreateDbContext())
		{
			var run = await db.Workflows.SingleAsync(row => row.Key == "NAME" || row.Key == "name");
			var job = await db.Jobs.SingleAsync(row => row.Workflow == run.Key);
			if (column == "Status") job.Status = "nonsense";
			if (column == "Updated") job.Updated = "yesterday";
			if (column == "Created") run.Created = "";
			await db.SaveChangesAsync();
		}

		var skipped = new List<string>();
		var stored = await _store.LoadAllAsync(skipped.Add);

		stored.Select(run => run.Workflow.Name).Should().Equal("good");
		skipped.Should().Equal("name");

		await _store.AddAsync(Run(), [Job("name", 2)]);
		(await _store.LoadAllAsync()).Should().HaveCount(2);
	}

	/// <summary>Saves take effect in the order of the calls, and a durable save is there when it completes.</summary>
	[Fact]
	public async Task SaveNow_AfterBufferedSave_KeepsTheNewest()
	{
		var run = Run();
		var job = Job(run.Name, 1);
		await _store.AddAsync(run, [job]);

		_store.Save(run with { Order = 7, Attempt = 2, Finished = Now });
		_store.Save(job with { State = "older" });
		await _store.SaveNowAsync(job with { Status = Status.Running, State = "newer", Order = 5, Warnings = 2 });
		var (stored, jobs) = (await _store.LoadAllAsync())[0];

		stored.Should().Be(run with { Order = 7, Attempt = 2, Finished = Now });
		jobs[0].Should().Be(job with { Status = Status.Running, State = "newer", Order = 5, Warnings = 2 });
	}

	/// <summary>A save that arrives after the row was deleted does not bring it back.</summary>
	[Fact]
	public async Task Save_DeletedRow_StaysDeleted()
	{
		var run = Run();
		var gone = Job(run.Name, 1);
		var kept = Job(run.Name, 2);
		await _store.AddAsync(run, [gone, kept]);

		await _store.DeleteJobsAsync(run.Name, [gone.Name]);
		_store.Save(gone with { Status = Status.Cancelled });
		await _store.FlushAsync(TestContext.Current.CancellationToken);
		(await _store.LoadAllAsync())[0].Jobs.Should().Equal(kept);

		await _store.DeleteAsync(run.Name);
		_store.Save(run);
		await _store.SaveNowAsync(kept).WaitAsync(TestContext.Current.CancellationToken);
		(await _store.LoadAllAsync()).Should().BeEmpty();
	}

	/// <summary>A save still waiting when its run is deleted never reaches a new run of the same name.</summary>
	[Fact]
	public async Task Delete_WithASaveWaiting_TheNewRunKeepsItsOwnState()
	{
		var run = Run();
		var job = Job(run.Name, 1);
		await _store.AddAsync(run, [job]);
		_store.Save(job with { State = "old" });
		_store.Save(run with { Attempt = 9 });

		await _store.DeleteAsync(run.Name);
		await _store.AddAsync(run, [job with { State = "new" }]);
		await _store.FlushAsync();

		var (stored, jobs) = (await _store.LoadAllAsync()).Should().ContainSingle().Subject;
		stored.Attempt.Should().Be(1);
		jobs.Should().ContainSingle().Which.State.Should().Be("new");
	}

	/// <summary>A name in another case or composition is the same row, letters outside ASCII included.</summary>
	[Fact]
	public async Task Add_SameNameInAnotherForm_IsOneRow()
	{
		var run = Run() with { Name = "Đợt Ấy" };
		var other = "đợt ấy".Normalize(NormalizationForm.FormD);
		await _store.AddAsync(run, [Job(run.Name, 1)]);

		await _store.AddAsync(run with { Name = other }, [Job(other, 1)]);

		(await _store.LoadAllAsync()).Should().ContainSingle().Which.Workflow.Name.Should().Be(other);
		await _store.DeleteAsync(run.Name);
		(await _store.LoadAllAsync()).Should().BeEmpty();
	}
}
