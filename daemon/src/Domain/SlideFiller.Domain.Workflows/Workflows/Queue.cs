/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Workflows
 * File: Queue.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Jobs;

using SlideFiller.Shared;

namespace SlideFiller.Domain.Workflows.Workflows;

/// <summary>The one list of work: the runs by their order, and in each its jobs.</summary>
public static class Queue
{
	/// <summary>Gets the jobs that have the places.</summary>
	/// <param name="runs">Runs; one without an order is not in the queue.</param>
	/// <param name="places">How many jobs may be worked on at once.</param>
	/// <param name="excluded">Jobs that are about to leave and take no place.</param>
	public static IReadOnlyList<Job> Placed(IEnumerable<Workflow> runs, int places, Func<Job, bool>? excluded = null)
	{
		return
		[
			.. runs.Where(run => run.Order is not null)
				.OrderBy(run => run.Order)
				.SelectMany(run => run.Jobs)
				.Where(job => job.Status is Status.Pending or Status.Running && excluded?.Invoke(job) != true)
				.Take(places)
		];
	}

	/// <summary>Moves items together, in the order given, to just before another one; all or nothing.</summary>
	/// <param name="items">The list, reordered in place.</param>
	/// <param name="nameOf">Identifier of an item.</param>
	/// <param name="moved">Items to move.</param>
	/// <param name="before">Item to put them before; <see langword="null" /> for the end.</param>
	/// <param name="queued">Whether an item has a place in the queue.</param>
	public static Outcome Move<T>(List<T> items, Func<T, string> nameOf, IReadOnlyList<string> moved, string? before,
		Func<T, bool> queued)
	{
		var byName = items.ToDictionary(nameOf, Naming.Names);
		var names = moved.Distinct(Naming.Names).ToList();
		var named = before is { } target ? [.. names, target] : names;

		if (!named.All(byName.ContainsKey)) return Outcome.NotFound;
		if (!named.All(name => queued(byName[name])) ||
		    (before is { } own && names.Contains(own, Naming.Names))) return Outcome.NotAllowed;

		var block = names.Select(name => byName[name]).ToList();
		items.RemoveAll(block.Contains);
		items.InsertRange(before is { } next ? items.IndexOf(byName[next]) : items.Count, block);
		return Outcome.Accepted;
	}
}
