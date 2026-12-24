/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller
 * File: RunBoard.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Collections.Concurrent;
using SlideFiller.Application.Workflows.Models;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Domain.Workflows.Workflows;
using SlideFiller.Protocol.Contract;
using Told = SlideFiller.Application.Workflows.Messages;
using Job = SlideFiller.Protocol.Contract.Job;
using Workflow = SlideFiller.Protocol.Contract.Workflow;

namespace SlideFiller.Server;

/// <summary>Where the files of a run belong: what the runtime does not know about them.</summary>
internal sealed record RunShape(string SaveFolder, string LogPath, IReadOnlyDictionary<JobId, FileShape> Files);

/// <summary>The workbook, worksheet and result of one file.</summary>
internal sealed record FileShape(string Workbook, string Path, string Worksheet, string Output);

/// <summary>
///     The tree run, workbook, file that clients see, under one revision. It is changed only by the events of the runtime
///     and tells each change to the clients, so what <see cref="List" /> answers holds exactly the events up to its
///     revision.
/// </summary>
/// <param name="shapeOf">Asked once for each run that appears.</param>
/// <param name="send">Queues an event for the clients; called under the lock, so events leave in revision order.</param>
internal sealed class RunBoard(Func<WorkflowId, RunShape> shapeOf, Action<string, object> send)
{
	// Read without the lock: log lines and slide progress must not wait for the tree.
	private readonly ConcurrentDictionary<string, (string Workflow, string Workbook)> _addresses = new();
	private readonly Lock _lock = new();
	private readonly Dictionary<string, Run> _runs = [];
	private long _revision;

	/// <summary>Every run with its tree, the queue first and then the others by age.</summary>
	public WorkflowList List()
	{
		lock (_lock)
		{
			return new WorkflowList(_revision,
			[
				.. _runs.Values.OrderBy(run => run.Row.Order ?? int.MaxValue).ThenBy(run => run.Row.Created).Select(Tree)
			]);
		}
	}

	/// <summary>Checks whether the file is in that workbook of that run.</summary>
	public bool Fits(SlideFiller.Protocol.Contract.JobRef job)
	{
		return _addresses.TryGetValue(job.Job, out var at) && at == (job.Workflow, job.Workbook);
	}

	/// <summary>The workbook of a file, or <see langword="null" /> when the file is unknown.</summary>
	public string? WorkbookOf(string job)
	{
		return _addresses.TryGetValue(job, out var at) ? at.Workbook : null;
	}

	/// <summary>Takes a change of the runs from the runtime; events of other kinds are ignored.</summary>
	public void Apply(Told.Event @event)
	{
		lock (_lock)
		{
			var time = @event.Timestamp;
			switch (@event)
			{
				case Told.WorkflowAdded added:
					Add(added.Workflow, time);
					break;
				case Told.WorkflowChanged changed when _runs.TryGetValue(changed.Workflow.Id.ToString(), out var run):
					run.Row = Row(changed.Workflow, run.Row.SaveFolder, run.Row.LogPath);
					send("workflow.changed", new WorkflowChanged(++_revision, run.Row, time));
					break;
				case Told.WorkflowDeleted deleted when _runs.Remove(deleted.Id.ToString(), out var run):
					foreach (var job in run.Books.SelectMany(book => book.Jobs)) _addresses.TryRemove(job.Id, out _);
					send("workflow.deleted", new WorkflowDeleted(++_revision, run.Row.Id, time));
					break;
				case Told.WorkflowsReordered reordered:
					Reorder([.. reordered.Workflows.Select(id => id.ToString())], time);
					break;
				case Told.JobChanged changed
					when _runs.TryGetValue(changed.Id.ToString(), out var run):
					Change(run, changed.Job, time);
					break;
				case Told.JobDeleted deleted
					when _runs.TryGetValue(deleted.Id.ToString(), out var run):
					Delete(run, deleted.Job.ToString(), time);
					break;
				case Told.JobsReordered reordered
					when _runs.TryGetValue(reordered.Id.ToString(), out var run):
					Reorder(run, [.. reordered.Jobs.Select(id => id.ToString())], time);
					break;
			}
		}
	}

	private void Add(WorkflowView view, DateTimeOffset time)
	{
		var shape = shapeOf(view.Id);
		var run = new Run { Row = Row(view, shape.SaveFolder, shape.LogPath) };
		foreach (var job in view.Jobs)
		{
			var file = shape.Files[job.Id];
			var book = run.Books.Find(b => b.Row.Id == file.Workbook);
			if (book is null)
				run.Books.Add(book = new Book { Row = new WorkbookRow(file.Workbook, file.Path, default, 0) });
			book.Jobs.Add(File(job, file.Worksheet, file.Output));
			_addresses[job.Id.ToString()] = (run.Row.Id, file.Workbook);
		}

		foreach (var book in run.Books) book.Row = Summed(book);
		_runs[run.Row.Id] = run;
		send("workflow.added", new WorkflowAdded(++_revision, Tree(run), time));
	}

	private void Change(Run run, JobView view, DateTimeOffset time)
	{
		var id = view.Id.ToString();
		foreach (var book in run.Books)
		{
			var at = book.Jobs.FindIndex(job => job.Id == id);
			if (at < 0) continue;

			book.Jobs[at] = File(view, book.Jobs[at].Worksheet, book.Jobs[at].Output);
			send("workflow.job.changed",
				new JobChanged(++_revision, run.Row.Id, book.Row.Id, book.Jobs[at], time));
			Sum(run, book, time);
			return;
		}
	}

	private void Delete(Run run, string id, DateTimeOffset time)
	{
		var book = run.Books.Find(b => b.Jobs.Exists(job => job.Id == id));
		if (book is null) return;

		book.Jobs.RemoveAll(job => job.Id == id);
		_addresses.TryRemove(id, out _);
		send("workflow.job.deleted", new JobDeleted(++_revision, run.Row.Id, book.Row.Id, id, time));
		if (book.Jobs.Count > 0)
		{
			Sum(run, book, time);
			return;
		}

		run.Books.Remove(book);
		send("workflow.workbook.deleted", new WorkbookDeleted(++_revision, run.Row.Id, book.Row.Id, time));
	}

	private void Sum(Run run, Book book, DateTimeOffset time)
	{
		var row = Summed(book);
		if (row == book.Row) return;

		book.Row = row;
		send("workflow.workbook.changed", new WorkbookChanged(++_revision, run.Row.Id, row, time));
	}

	// A client gives the listed items their position in the list as order, so the tree does the same.
	private void Reorder(IReadOnlyList<string> ids, DateTimeOffset time)
	{
		for (var i = 0; i < ids.Count; i++)
			if (_runs.TryGetValue(ids[i], out var run))
				run.Row = run.Row with { Order = i + 1 };
		send("workflow.reordered", new WorkflowsReordered(++_revision, ids, time));
	}

	private void Reorder(Run run, IReadOnlyList<string> ids, DateTimeOffset time)
	{
		var order = ids.Index().ToDictionary(item => item.Item, item => item.Index + 1);
		foreach (var book in run.Books)
			for (var i = 0; i < book.Jobs.Count; i++)
				if (order.TryGetValue(book.Jobs[i].Id, out var position))
					book.Jobs[i] = book.Jobs[i] with { Order = position };
		send("workflow.job.reordered", new JobsReordered(++_revision, run.Row.Id, ids, time));
	}

	private static WorkbookRow Summed(Book book)
	{
		return book.Row with
		{
			Status = book.Jobs.Select(job => job.Status).Combine(),
			Warnings = book.Jobs.Sum(job => job.Warnings)
		};
	}

	private static Workflow Tree(Run run)
	{
		var row = run.Row;
		return new Workflow(row.Id, row.Name, row.Status, row.Order, row.Created, row.Finished, row.SaveFolder,
			row.LogPath, row.Warnings,
			[
				.. run.Books.Select(book => new Workbook(book.Row.Id, book.Row.Path, book.Row.Status, book.Row.Warnings,
					[.. book.Jobs.OrderBy(job => job.Order ?? int.MaxValue)]))
			]);
	}

	private static WorkflowRow Row(WorkflowView view, string saveFolder, string logPath)
	{
		return new WorkflowRow(view.Id.ToString(), view.Name, view.Status, (int?)view.Order, view.Created,
			view.Finished, saveFolder, logPath, view.Warnings);
	}

	private static Job File(JobView view, string worksheet, string output)
	{
		return new Job(view.Id.ToString(), worksheet, output, view.Status, (int?)view.Order, view.Current, view.Total,
			view.Warnings, view.Finished, view.Error is null ? null : ProblemNames.ToWire(view.Error));
	}

	private sealed class Run
	{
		public required WorkflowRow Row { get; set; }

		public List<Book> Books { get; } = [];
	}

	private sealed class Book
	{
		public required WorkbookRow Row { get; set; }

		public List<Job> Jobs { get; } = [];
	}
}
