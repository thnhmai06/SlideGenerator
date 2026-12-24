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
using SlideFiller.Protocol.Contract;
using Told = SlideFiller.Application.Workflows.Messages;
using SlideFiller.Shared;

namespace SlideFiller.Server;

/// <summary>Where the worksheets of a run belong: what the runtime does not know about them.</summary>
internal sealed record RunShape(string SaveFolder, string LogPath, IReadOnlyDictionary<string, WorksheetShape> Worksheets);

/// <summary>The workbook, worksheet and result of one worksheet.</summary>
internal sealed record WorksheetShape(string Workbook, string Name, string Path, string Source, string Presentation);

/// <summary>
///     The tree run, workbook, worksheet that clients see, under one revision. It is changed only by the events of the runtime
///     and tells each change to the clients, so what <see cref="List" /> answers holds exactly the events up to its
///     revision.
/// </summary>
/// <param name="shapeOf">Asked once for each run that appears.</param>
/// <param name="send">Queues an event for the clients; called under the lock, so events leave in revision order.</param>
internal sealed class RunBoard(Func<string, RunShape> shapeOf, Action<string, object> send)
{
	// Read without the lock: a command must not wait for the tree. Keys are the names as they are told apart.
	private readonly ConcurrentDictionary<(string Run, string Workbook, string Worksheet), string> _addresses = new();
	private readonly Lock _lock = new();
	private readonly Dictionary<string, RunNode> _runs = new(Naming.Names);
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

	/// <summary>Returns the job of a worksheet, <see langword="null" /> when the run has no such one.</summary>
	public string? Find(WorksheetRef worksheet)
	{
		return _addresses.GetValueOrDefault(Address(worksheet.Run, worksheet.Workbook, worksheet.Worksheet));
	}

	private static (string, string, string) Address(string run, string workbook, string worksheet)
	{
		return (Naming.Key(run), Naming.Key(workbook), Naming.Key(worksheet));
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
				case Told.WorkflowChanged changed when _runs.TryGetValue(changed.Workflow.Name, out var run):
					run.Row = Row(changed.Workflow, run.Row.SaveFolder, run.Row.LogPath);
					send("run.changed", new RunChanged(++_revision, run.Row, time));
					break;
				case Told.WorkflowDeleted deleted when _runs.Remove(deleted.Workflow, out var run):
					foreach (var book in run.Books)
					foreach (var sheet in book.Worksheets)
						_addresses.TryRemove(Address(run.Row.Name, book.Row.Name, sheet.Row.Name), out _);
					send("run.deleted", new RunDeleted(++_revision, run.Row.Name, time));
					break;
				case Told.WorkflowsReordered reordered:
					Reorder(reordered.Workflows, time);
					break;
				case Told.JobChanged changed
					when _runs.TryGetValue(changed.Workflow, out var run):
					Change(run, changed.Job, time);
					break;
				case Told.JobDeleted deleted
					when _runs.TryGetValue(deleted.Workflow, out var run):
					Delete(run, deleted.Job, time);
					break;
				case Told.JobsReordered reordered
					when _runs.TryGetValue(reordered.Workflow, out var run):
					Reorder(run, reordered.Jobs, time);
					break;
			}
		}
	}

	private void Add(WorkflowView view, DateTimeOffset time)
	{
		var shape = shapeOf(view.Name);
		var run = new RunNode { Row = Row(view, shape.SaveFolder, shape.LogPath) };
		foreach (var job in view.Jobs)
		{
			var shaped = shape.Worksheets[job.Name];
			var book = run.Books.Find(b => b.Row.Name == shaped.Workbook);
			if (book is null)
				run.Books.Add(book = new Book { Row = new WorkbookInfo(shaped.Workbook, shaped.Path, default, 0) });
			book.Worksheets.Add(new Sheet(job.Name, Wire(job, shaped.Name, shaped.Source, shaped.Presentation)));
			_addresses[Address(run.Row.Name, shaped.Workbook, shaped.Name)] = job.Name;
		}

		foreach (var book in run.Books) book.Row = Summed(book);
		_runs[run.Row.Name] = run;
		send("run.added", new RunAdded(++_revision, Tree(run), time));
	}

	private void Change(RunNode run, JobView view, DateTimeOffset time)
	{
		foreach (var book in run.Books)
		{
			var at = book.Worksheets.FindIndex(sheet => sheet.Job == view.Name);
			if (at < 0) continue;

			var old = book.Worksheets[at].Row;
			var row = Wire(view, old.Name, old.Source, old.Presentation);
			book.Worksheets[at] = new Sheet(view.Name, row);
			send("run.worksheet.changed",
				new WorksheetChanged(++_revision, run.Row.Name, book.Row.Name, row, time));
			Sum(run, book, time);
			return;
		}
	}

	private void Delete(RunNode run, string job, DateTimeOffset time)
	{
		var book = run.Books.Find(b => b.Worksheets.Exists(sheet => sheet.Job == job));
		if (book is null) return;

		var name = book.Worksheets.Find(sheet => sheet.Job == job)!.Row.Name;
		book.Worksheets.RemoveAll(sheet => sheet.Job == job);
		_addresses.TryRemove(Address(run.Row.Name, book.Row.Name, name), out _);
		send("run.worksheet.deleted", new WorksheetDeleted(++_revision, run.Row.Name, book.Row.Name, name, time));
		if (book.Worksheets.Count > 0)
		{
			Sum(run, book, time);
			return;
		}

		run.Books.Remove(book);
		send("run.workbook.deleted", new WorkbookDeleted(++_revision, run.Row.Name, book.Row.Name, time));
	}

	private void Sum(RunNode run, Book book, DateTimeOffset time)
	{
		var row = Summed(book);
		if (row == book.Row) return;

		book.Row = row;
		send("run.workbook.changed", new WorkbookChanged(++_revision, run.Row.Name, row, time));
	}

	// A client gives the listed items their position in the list as order, so the tree does the same.
	private void Reorder(IReadOnlyList<string> ids, DateTimeOffset time)
	{
		for (var i = 0; i < ids.Count; i++)
			if (_runs.TryGetValue(ids[i], out var run))
				run.Row = run.Row with { Order = i + 1 };
		send("run.reordered", new RunsReordered(++_revision, ids, time));
	}

	private void Reorder(RunNode run, IReadOnlyList<string> jobs, DateTimeOffset time)
	{
		var order = jobs.Index().ToDictionary(item => item.Item, item => item.Index + 1);
		var named = new Dictionary<string, WorksheetName>();
		foreach (var book in run.Books)
			for (var i = 0; i < book.Worksheets.Count; i++)
				if (order.TryGetValue(book.Worksheets[i].Job, out var position))
				{
					var sheet = book.Worksheets[i];
					book.Worksheets[i] = sheet with { Row = sheet.Row with { Order = position } };
					named[sheet.Job] = new WorksheetName(book.Row.Name, sheet.Row.Name);
				}

		send("run.worksheet.reordered",
			new WorksheetsReordered(++_revision, run.Row.Name, [.. jobs.Select(job => named[job])], time));
	}

	private static WorkbookInfo Summed(Book book)
	{
		return book.Row with
		{
			Status = book.Worksheets.Select(sheet => sheet.Row.Status).Combine(),
			Warnings = book.Worksheets.Sum(sheet => sheet.Row.Warnings)
		};
	}

	private static Run Tree(RunNode run)
	{
		var row = run.Row;
		return new Run(row.Name, row.Status, row.Order, row.Created, row.Finished, row.SaveFolder,
			row.LogPath, row.Warnings,
			[
				.. run.Books.Select(book => new Workbook(book.Row.Name, book.Row.Path, book.Row.Status, book.Row.Warnings,
					[.. book.Worksheets.Select(sheet => sheet.Row).OrderBy(sheet => sheet.Order ?? int.MaxValue)]))
			]);
	}

	private static RunInfo Row(WorkflowView view, string saveFolder, string logPath)
	{
		return new RunInfo(view.Name, view.Status, (int?)view.Order, view.Created,
			view.Finished, saveFolder, logPath, view.Warnings);
	}

	private static Worksheet Wire(JobView view, string name, string source, string presentation)
	{
		return new Worksheet(name, source, presentation, view.Status, (int?)view.Order, view.Current, view.Total,
			view.Warnings, view.Finished, view.Error is null ? null : ProblemNames.ToWire(view.Error));
	}

	private sealed class RunNode
	{
		public required RunInfo Row { get; set; }

		public List<Book> Books { get; } = [];
	}

	private sealed class Book
	{
		public required WorkbookInfo Row { get; set; }

		public List<Sheet> Worksheets { get; } = [];
	}

	private sealed record Sheet(string Job, Worksheet Row);
}
