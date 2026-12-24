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

namespace SlideFiller.Server;

/// <summary>Where the worksheets of a run belong: what the runtime does not know about them.</summary>
internal sealed record RunShape(string SaveFolder, string LogPath, IReadOnlyDictionary<JobId, WorksheetShape> Worksheets);

/// <summary>The workbook, worksheet and result of one worksheet.</summary>
internal sealed record WorksheetShape(string Workbook, string Path, string Source, string Presentation);

/// <summary>
///     The tree run, workbook, worksheet that clients see, under one revision. It is changed only by the events of the runtime
///     and tells each change to the clients, so what <see cref="List" /> answers holds exactly the events up to its
///     revision.
/// </summary>
/// <param name="shapeOf">Asked once for each run that appears.</param>
/// <param name="send">Queues an event for the clients; called under the lock, so events leave in revision order.</param>
internal sealed class RunBoard(Func<WorkflowId, RunShape> shapeOf, Action<string, object> send)
{
	// Read without the lock: log lines and row progress must not wait for the tree.
	private readonly ConcurrentDictionary<string, (string Run, string Workbook)> _addresses = new();
	private readonly Lock _lock = new();
	private readonly Dictionary<string, RunNode> _runs = [];
	private long _revision;

	/// <summary>Every run with its tree, the queue first and then the others by age.</summary>
	public RunList List()
	{
		lock (_lock)
		{
			return new RunList(_revision,
			[
				.. _runs.Values.OrderBy(run => run.Row.Order ?? int.MaxValue).ThenBy(run => run.Row.Created).Select(Tree)
			]);
		}
	}

	/// <summary>Checks whether the worksheet is in that workbook of that run.</summary>
	public bool Fits(WorksheetRef worksheet)
	{
		return _addresses.TryGetValue(worksheet.Worksheet, out var at) && at == (worksheet.Run, worksheet.Workbook);
	}

	/// <summary>The workbook of a worksheet, or <see langword="null" /> when the worksheet is unknown.</summary>
	public string? WorkbookOf(string worksheet)
	{
		return _addresses.TryGetValue(worksheet, out var at) ? at.Workbook : null;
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
					send("run.changed", new RunChanged(++_revision, run.Row, time));
					break;
				case Told.WorkflowDeleted deleted when _runs.Remove(deleted.Id.ToString(), out var run):
					foreach (var job in run.Books.SelectMany(book => book.Worksheets)) _addresses.TryRemove(job.Id, out _);
					send("run.deleted", new RunDeleted(++_revision, run.Row.Id, time));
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
		var run = new RunNode { Row = Row(view, shape.SaveFolder, shape.LogPath) };
		foreach (var job in view.Jobs)
		{
			var shaped = shape.Worksheets[job.Id];
			var book = run.Books.Find(b => b.Row.Id == shaped.Workbook);
			if (book is null)
				run.Books.Add(book = new Book { Row = new WorkbookRow(shaped.Workbook, shaped.Path, default, 0) });
			book.Worksheets.Add(Wire(job, shaped.Source, shaped.Presentation));
			_addresses[job.Id.ToString()] = (run.Row.Id, shaped.Workbook);
		}

		foreach (var book in run.Books) book.Row = Summed(book);
		_runs[run.Row.Id] = run;
		send("run.added", new RunAdded(++_revision, Tree(run), time));
	}

	private void Change(RunNode run, JobView view, DateTimeOffset time)
	{
		var id = view.Id.ToString();
		foreach (var book in run.Books)
		{
			var at = book.Worksheets.FindIndex(job => job.Id == id);
			if (at < 0) continue;

			book.Worksheets[at] = Wire(view, book.Worksheets[at].Source, book.Worksheets[at].Presentation);
			send("run.worksheet.changed",
				new WorksheetChanged(++_revision, run.Row.Id, book.Row.Id, book.Worksheets[at], time));
			Sum(run, book, time);
			return;
		}
	}

	private void Delete(RunNode run, string id, DateTimeOffset time)
	{
		var book = run.Books.Find(b => b.Worksheets.Exists(job => job.Id == id));
		if (book is null) return;

		book.Worksheets.RemoveAll(job => job.Id == id);
		_addresses.TryRemove(id, out _);
		send("run.worksheet.deleted", new WorksheetDeleted(++_revision, run.Row.Id, book.Row.Id, id, time));
		if (book.Worksheets.Count > 0)
		{
			Sum(run, book, time);
			return;
		}

		run.Books.Remove(book);
		send("run.workbook.deleted", new WorkbookDeleted(++_revision, run.Row.Id, book.Row.Id, time));
	}

	private void Sum(RunNode run, Book book, DateTimeOffset time)
	{
		var row = Summed(book);
		if (row == book.Row) return;

		book.Row = row;
		send("run.workbook.changed", new WorkbookChanged(++_revision, run.Row.Id, row, time));
	}

	// A client gives the listed items their position in the list as order, so the tree does the same.
	private void Reorder(IReadOnlyList<string> ids, DateTimeOffset time)
	{
		for (var i = 0; i < ids.Count; i++)
			if (_runs.TryGetValue(ids[i], out var run))
				run.Row = run.Row with { Order = i + 1 };
		send("run.reordered", new RunsReordered(++_revision, ids, time));
	}

	private void Reorder(RunNode run, IReadOnlyList<string> ids, DateTimeOffset time)
	{
		var order = ids.Index().ToDictionary(item => item.Item, item => item.Index + 1);
		foreach (var book in run.Books)
			for (var i = 0; i < book.Worksheets.Count; i++)
				if (order.TryGetValue(book.Worksheets[i].Id, out var position))
					book.Worksheets[i] = book.Worksheets[i] with { Order = position };
		send("run.worksheet.reordered", new WorksheetsReordered(++_revision, run.Row.Id, ids, time));
	}

	private static WorkbookRow Summed(Book book)
	{
		return book.Row with
		{
			Status = book.Worksheets.Select(job => job.Status).Combine(),
			Warnings = book.Worksheets.Sum(job => job.Warnings)
		};
	}

	private static Run Tree(RunNode run)
	{
		var row = run.Row;
		return new Run(row.Id, row.Name, row.Status, row.Order, row.Created, row.Finished, row.SaveFolder,
			row.LogPath, row.Warnings,
			[
				.. run.Books.Select(book => new Workbook(book.Row.Id, book.Row.Path, book.Row.Status, book.Row.Warnings,
					[.. book.Worksheets.OrderBy(job => job.Order ?? int.MaxValue)]))
			]);
	}

	private static RunRow Row(WorkflowView view, string saveFolder, string logPath)
	{
		return new RunRow(view.Id.ToString(), view.Name, view.Status, (int?)view.Order, view.Created,
			view.Finished, saveFolder, logPath, view.Warnings);
	}

	private static Worksheet Wire(JobView view, string source, string presentation)
	{
		return new Worksheet(view.Id.ToString(), source, presentation, view.Status, (int?)view.Order, view.Current, view.Total,
			view.Warnings, view.Finished, view.Error is null ? null : ProblemNames.ToWire(view.Error));
	}

	private sealed class RunNode
	{
		public required RunRow Row { get; set; }

		public List<Book> Books { get; } = [];
	}

	private sealed class Book
	{
		public required WorkbookRow Row { get; set; }

		public List<Worksheet> Worksheets { get; } = [];
	}
}
