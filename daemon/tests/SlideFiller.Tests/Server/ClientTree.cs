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
	private readonly Dictionary<string, Workflow> _runs = [];

	public ClientTree()
	{
	}

	public ClientTree(WorkflowList list)
	{
		Revision = list.Revision;
		foreach (var run in list.Workflows) _runs.Add(run.Id, run);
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
			case WorkflowAdded e:
				_runs[e.Workflow.Id] = e.Workflow;
				break;
			case WorkflowChanged { Workflow: var row }:
				_runs[row.Id] = new Workflow(row.Id, row.Name, row.Status, row.Order, row.Created, row.Finished,
					row.SaveFolder, row.LogPath, row.Warnings, _runs[row.Id].Workbooks);
				break;
			case WorkflowDeleted e:
				_runs.Remove(e.Workflow);
				break;
			case WorkflowsReordered e:
				for (var i = 0; i < e.Workflows.Count; i++)
					_runs[e.Workflows[i]] = _runs[e.Workflows[i]] with { Order = i + 1 };
				break;
			case WorkbookChanged { Workbook: var row } e:
				Edit(e.Workflow, row.Id,
					book => new Workbook(row.Id, row.Path, row.Status, row.Warnings, book.Jobs));
				break;
			case WorkbookDeleted e:
				_runs[e.Workflow] = _runs[e.Workflow] with
				{
					Workbooks = [.. _runs[e.Workflow].Workbooks.Where(book => book.Id != e.Workbook)]
				};
				break;
			case JobChanged e:
				Edit(e.Workflow, e.Workbook,
					book => book with { Jobs = [.. book.Jobs.Select(job => job.Id == e.Job.Id ? e.Job : job)] });
				break;
			case JobDeleted e:
				Edit(e.Workflow, e.Workbook,
					book => book with { Jobs = [.. book.Jobs.Where(job => job.Id != e.Job)] });
				break;
			case JobsReordered e:
				_runs[e.Workflow] = _runs[e.Workflow] with
				{
					Workbooks =
					[
						.. _runs[e.Workflow].Workbooks.Select(book => book with
						{
							Jobs =
							[
								.. book.Jobs.Select(job => e.Jobs.Index().FirstOrDefault(i => i.Item == job.Id) is
									{ Item: not null } found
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
		return JsonSerializer.Serialize(_runs.Values.OrderBy(run => run.Id, StringComparer.Ordinal).Select(run => run with
		{
			Workbooks =
			[
				.. run.Workbooks.OrderBy(book => book.Id, StringComparer.Ordinal)
					.Select(book => book with { Jobs = [.. book.Jobs.OrderBy(job => job.Id, StringComparer.Ordinal)] })
			]
		}), ProtocolJson.Options);
	}

	private void Edit(string run, string workbook, Func<Workbook, Workbook> edit)
	{
		_runs[run] = _runs[run] with
		{
			Workbooks = [.. _runs[run].Workbooks.Select(book => book.Id == workbook ? edit(book) : book)]
		};
	}
}
