/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Tests
 * File: ClientTree.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.Json;
using SlideFiller.Protocol.Contract;

namespace SlideFiller.Tests.Server;

/// <summary>The runs as a client keeps them: a list that was read, with the events after it applied.</summary>
internal sealed class ClientTree
{
	private readonly Dictionary<string, Run> _runs = [];

	public ClientTree()
	{
	}

	public ClientTree(RunList list)
	{
		Revision = list.Revision;
		foreach (var run in list.Runs) _runs.Add(run.Name, run);
	}

	public long Revision { get; private set; }

	/// <summary>Applies an event of the runs; one the tree already holds is dropped.</summary>
	public void Apply(object @event)
	{
		if (@event.GetType().GetProperty("Revision")?.GetValue(@event) is not long revision || revision <= Revision)
			return;

		Revision = revision;
		switch (@event)
		{
			case RunAdded e:
				_runs[e.Run.Name] = e.Run;
				break;
			case RunChanged { Run: var row }:
				_runs[row.Name] = new Run(row.Name, row.Status, row.Order, row.Created, row.Finished,
					row.SaveFolder, row.LogPath, row.Warnings, _runs[row.Name].Workbooks);
				break;
			case RunDeleted e:
				_runs.Remove(e.Run);
				break;
			case RunsReordered e:
				for (var i = 0; i < e.Runs.Count; i++)
					_runs[e.Runs[i]] = _runs[e.Runs[i]] with { Order = i + 1 };
				break;
			case WorkbookChanged { Workbook: var row } e:
				Edit(e.Run, row.Name,
					book => new Workbook(row.Name, row.Path, row.Status, row.Warnings, book.Worksheets));
				break;
			case WorkbookDeleted e:
				_runs[e.Run] = _runs[e.Run] with
				{
					Workbooks = [.. _runs[e.Run].Workbooks.Where(book => book.Name != e.Workbook)]
				};
				break;
			case WorksheetChanged e:
				Edit(e.Run, e.Workbook,
					book => book with { Worksheets = [.. book.Worksheets.Select(job => job.Name == e.Worksheet.Name ? e.Worksheet : job)] });
				break;
			case WorksheetDeleted e:
				Edit(e.Run, e.Workbook,
					book => book with { Worksheets = [.. book.Worksheets.Where(job => job.Name != e.Worksheet)] });
				break;
			case WorksheetsReordered e:
				_runs[e.Run] = _runs[e.Run] with
				{
					Workbooks =
					[
						.. _runs[e.Run].Workbooks.Select(book => book with
						{
							Worksheets =
							[
								.. book.Worksheets.Select(job => e.Worksheets.Index()
									.FirstOrDefault(i => i.Item == new WorksheetName(book.Name, job.Name)) is { Item: not null } found
									? job with { Order = found.Index + 1 }
									: job)
							]
						})
					]
				};
				break;
		}
	}

	/// <summary>The tree as text, so that two can be compared; the order of lists does not count.</summary>
	public override string ToString()
	{
		return JsonSerializer.Serialize(_runs.Values.OrderBy(run => run.Name, StringComparer.Ordinal).Select(run => run with
		{
			Workbooks =
			[
				.. run.Workbooks.OrderBy(book => book.Name, StringComparer.Ordinal)
					.Select(book => book with { Worksheets = [.. book.Worksheets.OrderBy(job => job.Name, StringComparer.Ordinal)] })
			]
		}), ProtocolJson.Options);
	}

	private void Edit(string run, string workbook, Func<Workbook, Workbook> edit)
	{
		_runs[run] = _runs[run] with
		{
			Workbooks = [.. _runs[run].Workbooks.Select(book => book.Name == workbook ? edit(book) : book)]
		};
	}
}
