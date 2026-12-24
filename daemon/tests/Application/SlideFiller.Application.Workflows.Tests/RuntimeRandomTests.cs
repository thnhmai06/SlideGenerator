/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Workflows.Tests
 * File: RuntimeRandomTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Shared;
using Xunit;

namespace SlideFiller.Application.Workflows.Tests;

/// <summary>Random commands in random order, checked after each step.</summary>
public sealed class RuntimeRandomTests
{
	/// <summary>
	///     Whenever nothing is unwinding, the first places of the queue are what runs, never more than the limit, and the
	///     store holds what is in memory.
	/// </summary>
	[Theory]
	[InlineData(1)]
	[InlineData(2)]
	[InlineData(3)]
	[InlineData(4)]
	[InlineData(5)]
	public async Task RandomCommands_KeepTheRules(int seed)
	{
		var random = new Random(seed);
		var host = new Host();
		var runs = new List<TestWorkflow>();
		var story = new List<string>();
		var checks = 0;

		for (var round = 0; round < 200; round++)
		{
			story.Add(await Step(host, runs, random));
			var because = $"seed {seed}: {string.Join(", ", story.TakeLast(8))}";

			// A slow job stays until a later step ends it; everything else ends by itself.
			await host.Until(() => host.Runtime.Interrupted.All(job => job is FakeJob { Slow: true, Running: true }));
			host.Overruns.Should().BeEmpty(because);
			if (host.Runtime.Interrupted.Count > 0) continue;

			Check(host, because);
			checks++;
		}

		foreach (var run in runs) host.Runtime.Stop([run.Name]);
		foreach (var job in host.Runtime.Interrupted.Cast<FakeJob>()) job.Unwind();
		await host.Runtime.WaitIdleAsync();
		checks.Should().BeGreaterThan(100);
		host.Runtime.IsBusy.Should().BeFalse();
	}

	private static readonly string[] Pool = ["Đợt", "đợt", "a?b", "a*b", "c", "d", "e"];

	private static async Task<string> Step(Host host, List<TestWorkflow> runs, Random random)
	{
		var live = host.Runtime.All.Cast<TestWorkflow>().OrderBy(run => runs.IndexOf(run)).ToList();
		var op = live.Count == 0 ? 0 : random.Next(14);
		if (op == 0 && live.Count >= 4) op = 1;
		if (op == 0)
		{
			// Few names, some of them the same one in another form, so that a name is often reused or still taken.
			var name = Pool[random.Next(Pool.Length)];
			string[] names = [.. Enumerable.Range(0, random.Next(1, 4)).Select(i => $"j{i}")];
			// A run that is there keeps its name. A deleted one gives it up on its own time, so no rule for that one.
			var there = host.Runtime.All.Any(run =>
				string.Equals(Naming.FolderName(run.Name), Naming.FolderName(name), StringComparison.OrdinalIgnoreCase));
			TestWorkflow run;
			try
			{
				run = await host.StartAs(name, names);
			}
			catch (InvalidOperationException)
			{
				return $"refused {name}";
			}

			there.Should().BeFalse($"{name} was taken");
			foreach (var added in run.Jobs.Cast<FakeJob>()) added.Slow = random.Next(4) == 0;
			runs.Add(run);
			return "start";
		}

		var target = live[random.Next(live.Count)];
		var jobs = target.Jobs.Cast<FakeJob>().ToList();
		var job = jobs.Count == 0 ? null : jobs[random.Next(jobs.Count)];
		switch (op)
		{
			case 1 when job is not null: return $"pause {job.Name} {host.Pause(target, job.Name)}";
			case 2 when job is not null: return $"resume {job.Name} {host.Resume(target, job.Name)}";
			case 3 when job is not null: return $"stop {job.Name} {host.Stop(target, job.Name)}";
			case 4 when job is not null: return $"delete {job.Name} {await host.Delete(target, job.Name)}";
			case 5: return $"pause run {host.Runtime.Pause([target.Name])[0]}";
			case 6: return $"resume run {host.Runtime.Resume([target.Name])[0]}";
			case 7: return $"stop run {host.Runtime.Stop([target.Name])[0]}";
			case 8 when random.Next(3) == 0:
				// The answer waits for the slow jobs, which a later step ends.
				_ = host.Runtime.DeleteAsync([target.Name]);
				return "delete run";
			case 9:
				var other = live[random.Next(live.Count)].Name;
				return $"reorder {host.Runtime.Reorder([target.Name], random.Next(3) == 0 ? null : other)}";
			case 10 when job is not null:
				var before = jobs[random.Next(jobs.Count)].Name;
				return $"reorder jobs {host.Runtime.ReorderJobs(target.Name, [job.Name], random.Next(3) == 0 ? null : before)}";
			case 11:
				// A job that got its place under the old limit may still be about to enter; it must not count as too many.
				await host.Until(() => live.SelectMany(run => run.Jobs.Cast<FakeJob>())
					.All(j => j.Counted || j.Status != Status.Running));
				host.Places = random.Next(1, 5);
				host.Runtime.Rebalance();
				return $"places {host.Places}";
			default:
				var running = live.SelectMany(run => run.Jobs.Cast<FakeJob>())
					.Where(j => j.Status == Status.Running).ToList();
				if (running.Count == 0) return "nothing";

				var ending = running[random.Next(running.Count)];
				var runsBefore = ending.Runs;
				// An interrupted one is slow and inside: it may end by itself or give way.
				var interrupted = host.Runtime.Interrupted.Contains(ending);
				var how = random.Next(interrupted ? 3 : 2);
				if (how == 0) ending.Complete();
				else if (how == 1) ending.Fail(new UnexpectedProblem("broken"));
				else ending.Unwind();
				await host.Until(() => ending.Status != Status.Running || ending.Runs > runsBefore + 1);
				return $"end {ending.Name} {how}";
		}
	}

	private static void Check(Host host, string because)
	{
		var views = host.Runtime.List();
		var queue = views.Where(run => run.Order is not null).SelectMany(run => run.Jobs)
			.Where(job => job.Status is Status.Pending or Status.Running).ToList();
		queue.Where(job => job.Status == Status.Running).Should().Equal(queue.Take(host.Places), because);
		views.SelectMany(run => run.Jobs).Count(job => job.Status == Status.Running).Should()
			.BeLessThanOrEqualTo(host.Places, because);

		foreach (var run in views)
		{
			run.Status.Should().Be(run.Jobs.Select(job => job.Status).Combine(), because);
			(run.Order is not null).Should().Be(run.Status.IsQueued, because);
			var stored = host.Store.Runs[run.Name];
			(stored.Order, stored.Attempt, stored.Finished).Should()
				.Be((run.Order, run.Attempt, run.Finished), because);
			foreach (var job in run.Jobs)
			{
				var row = host.Store.Jobs[(run.Name, job.Name)];
				(row.Status, row.Attempt, row.Finished).Should().Be((job.Status, job.Attempt, job.Finished), because);
				if (job.Order is { } order) row.Order.Should().Be(order, because);
			}
		}

		host.Store.Runs.Should().HaveCount(views.Count, because);
		host.Store.Jobs.Should().HaveCount(views.Sum(run => run.Jobs.Count), because);
	}
}
