/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Tests
 * File: RunBoardTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideFiller.Application.Workflows.Models;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Domain.Workflows.Workflows;
using SlideFiller.Protocol.Contract;
using SlideFiller.Server;
using Xunit;
using Told = SlideFiller.Application.Workflows.Messages;
using WorksheetRef = SlideFiller.Protocol.Contract.WorksheetRef;

namespace SlideFiller.Tests.Server;

/// <summary>The tree of runs the daemon shows its clients.</summary>
public sealed class RunBoardTests
{
	/// <summary>A change of a file is told for the file, then its workbook, then its run.</summary>
	[Fact]
	public void Apply_JobChanged_TellsFileThenWorkbookThenRun()
	{
		var runs = new FakeRuns();
		var told = new List<(string Name, object Body)>();
		var board = new RunBoard(runs.Shape, (name, body) => told.Add((name, body)));
		var run = runs.Add(1, 2);
		board.Apply(runs.Added(run));
		told.Clear();

		run.Jobs[0] = run.Jobs[0] with { Status = Status.Running, Warnings = 1 };
		board.Apply(new Told.JobChanged(run.Id, run.Jobs[0]));
		board.Apply(new Told.WorkflowChanged(run.View() with { Jobs = [] }));

		told.Select(t => t.Name).Should()
			.Equal("run.worksheet.changed", "run.workbook.changed", "run.changed");
		told.Select(t => ((dynamic)t.Body).Revision).Cast<long>().Should().Equal(2, 3, 4);
		var workbook = ((WorkbookChanged)told[1].Body).Workbook;
		workbook.Status.Should().Be(Status.Running);
		workbook.Warnings.Should().Be(1);
	}

	/// <summary>A workbook row is told only when it differs.</summary>
	[Fact]
	public void Apply_JobProgressed_LeavesTheWorkbookAlone()
	{
		var runs = new FakeRuns();
		var told = new List<string>();
		var board = new RunBoard(runs.Shape, (name, _) => told.Add(name));
		var run = runs.Add(1, 2);
		board.Apply(runs.Added(run));
		told.Clear();

		board.Apply(new Told.JobChanged(run.Id, run.Jobs[0] with { Current = 3 }));

		told.Should().Equal("run.worksheet.changed");
	}

	/// <summary>The last file of a workbook and of a run takes them with it, from the inside out.</summary>
	[Fact]
	public void Apply_LastJobDeleted_TellsFromTheInsideOut()
	{
		var runs = new FakeRuns();
		var told = new List<string>();
		var board = new RunBoard(runs.Shape, (name, _) => told.Add(name));
		var run = runs.Add(1, 1);
		board.Apply(runs.Added(run));
		told.Clear();

		board.Apply(new Told.JobDeleted(run.Id, run.Jobs[0].Id));
		board.Apply(new Told.WorkflowDeleted(run.Id));

		told.Should().Equal("run.worksheet.deleted", "run.workbook.deleted", "run.deleted");
		board.List().Runs.Should().BeEmpty();
	}

	/// <summary>An address fits when the file is in that workbook of that run.</summary>
	[Fact]
	public void Fits_ChecksTheWholeAddress()
	{
		var runs = new FakeRuns();
		var board = new RunBoard(runs.Shape, (_, _) => { });
		var run = runs.Add(2, 1);
		board.Apply(runs.Added(run));
		var files = board.List().Runs[0].Workbooks;
		var job = files[0].Worksheets[0].Id;

		board.Fits(new WorksheetRef(run.Id.ToString(), files[0].Id, job)).Should().BeTrue();
		board.Fits(new WorksheetRef(run.Id.ToString(), files[1].Id, job)).Should().BeFalse();
		board.Fits(new WorksheetRef("x", files[0].Id, job)).Should().BeFalse();
	}

	/// <summary>
	///     A client that connects at any moment, while thirty files change on another thread, ends with the same tree as
	///     one that was there all along, and what it read holds exactly the events up to its revision.
	/// </summary>
	[Fact]
	public async Task List_WhileFilesChange_HoldsExactlyTheEventsUpToItsRevision()
	{
		for (var round = 0; round < 200; round++)
		{
			var random = new Random(round);
			var runs = new FakeRuns();
			var all = new List<object>();
			var late = new List<object>();
			var listening = false;
			var board = new RunBoard(runs.Shape, (_, body) =>
			{
				all.Add(body);
				if (Volatile.Read(ref listening)) late.Add(body);
			});
			for (var i = 0; i < 3; i++) board.Apply(runs.Added(runs.Add(2, 5)));

			const int steps = 120;
			var connectAt = random.Next(steps);
			var connect = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			var writer = Task.Run(() =>
			{
				for (var step = 0; step < steps; step++)
				{
					if (step == connectAt) connect.SetResult();
					runs.Change(random, board);
				}
			});

			await connect.Task.WaitAsync(DaemonHarness.Timeout);
			Volatile.Write(ref listening, true);
			var read = board.List();
			await writer.WaitAsync(DaemonHarness.Timeout);

			all.Select(e => (long)((dynamic)e).Revision).Should().Equal(Enumerable.Range(1, all.Count).Select(i => (long)i));
			var upToRead = new ClientTree();
			foreach (var e in all.Take((int)read.Revision)) upToRead.Apply(e);
			new ClientTree(read).ToString().Should().Be(upToRead.ToString(), "round {0}", round);

			var early = new ClientTree();
			foreach (var e in all) early.Apply(e);
			var joined = new ClientTree(read);
			foreach (var e in late) joined.Apply(e);
			joined.ToString().Should().Be(early.ToString(), "round {0}", round);
			new ClientTree(board.List()).ToString().Should().Be(early.ToString(), "round {0}", round);
		}
	}

	/// <summary>Stands in for the runtime: runs of thirty files that change, with the events it would publish.</summary>
	private sealed class FakeRuns
	{
		private readonly Dictionary<WorkflowId, FakeRun> _runs = [];
		private readonly Dictionary<WorkflowId, RunShape> _shapes = [];

		public RunShape Shape(WorkflowId id)
		{
			return _shapes[id];
		}

		public FakeRun Add(int workbooks, int files)
		{
			var run = new FakeRun(WorkflowId.New());
			var shape = new Dictionary<JobId, WorksheetShape>();
			for (var book = 0; book < workbooks; book++)
			{
				var workbook = Guid.NewGuid().ToString();
				for (var file = 0; file < files; file++)
				{
					var job = new JobView(JobId.New(), "test", Status.Pending, run.Jobs.Count + 1, null, 1, 0, null, 0,
						null);
					run.Jobs.Add(job);
					shape.Add(job.Id, new WorksheetShape(workbook, $"/in/{book}.xlsx", $"S{file}", $"/out/{book}/{file}.pptx"));
				}
			}

			_runs.Add(run.Id, run);
			_shapes.Add(run.Id, new RunShape("/out", $"/logs/{run.Id}.log", shape));
			return run;
		}

		public Told.WorkflowAdded Added(FakeRun run)
		{
			return new Told.WorkflowAdded(run.View());
		}

		/// <summary>One random change, told as the runtime would.</summary>
		public void Change(Random random, RunBoard board)
		{
			if (_runs.Count == 0)
			{
				board.Apply(Added(Add(2, 5)));
				return;
			}

			var run = _runs.Values.ElementAt(random.Next(_runs.Count));
			var at = random.Next(run.Jobs.Count);
			switch (random.Next(10))
			{
				case 0:
					var gone = run.Jobs[at];
					run.Jobs.RemoveAt(at);
					board.Apply(new Told.JobDeleted(run.Id, gone.Id));
					if (run.Jobs.Count > 0) board.Apply(new Told.WorkflowChanged(run.View() with { Jobs = [] }));
					else Delete(run, board);
					break;
				case 1:
					var moved = run.Jobs.OrderBy(_ => random.Next()).ToList();
					for (var i = 0; i < moved.Count; i++) run.Jobs[run.Jobs.IndexOf(moved[i])] = moved[i] with { Order = i + 1 };
					board.Apply(new Told.JobsReordered(run.Id, [.. moved.Select(job => job.Id)]));
					break;
				case 2:
					board.Apply(new Told.WorkflowsReordered([.. _runs.Keys.OrderBy(_ => random.Next())]));
					break;
				case 3 when _runs.Count < 3:
					board.Apply(Added(Add(2, 5)));
					break;
				case 4 when random.Next(4) == 0:
					Delete(run, board);
					break;
				default:
					var job = run.Jobs[at] with
					{
						Status = (Status)random.Next(Enum.GetValues<Status>().Length),
						Current = random.Next(50),
						Warnings = random.Next(3)
					};
					run.Jobs[at] = job;
					board.Apply(new Told.JobChanged(run.Id, job));
					board.Apply(new Told.WorkflowChanged(run.View() with { Jobs = [] }));
					break;
			}
		}

		private void Delete(FakeRun run, RunBoard board)
		{
			_runs.Remove(run.Id);
			board.Apply(new Told.WorkflowDeleted(run.Id));
		}
	}

	private sealed class FakeRun(WorkflowId id)
	{
		public WorkflowId Id { get; } = id;

		public List<JobView> Jobs { get; } = [];

		public WorkflowView View()
		{
			return new WorkflowView(Id, "test", "Run", Jobs.Select(job => job.Status).Combine(), 1,
				DateTimeOffset.UnixEpoch, null, 1, Jobs.Sum(job => job.Warnings), [.. Jobs]);
		}
	}
}
