/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Workflows.Tests
 * File: QueueTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Domain.Workflows.Workflows;
using Xunit;

namespace SlideFiller.Domain.Workflows.Tests.Unit;

/// <summary>The pure rules: the status of a run, the commands a job accepts, the places and the reordering.</summary>
public sealed class QueueTests
{
	private const Status P = Status.Pending, R = Status.Running, S = Status.Paused, C = Status.Complete,
		F = Status.Failed, X = Status.Cancelled;

	/// <summary>Every pair of job statuses gives the status of the first rule that fits.</summary>
	[Theory]
	[InlineData(P, P, P)] [InlineData(P, R, R)] [InlineData(P, S, P)] [InlineData(P, C, P)] [InlineData(P, F, P)]
	[InlineData(P, X, P)] [InlineData(R, R, R)] [InlineData(R, S, R)] [InlineData(R, C, R)] [InlineData(R, F, R)]
	[InlineData(R, X, R)] [InlineData(S, S, S)] [InlineData(S, C, S)] [InlineData(S, F, S)] [InlineData(S, X, S)]
	[InlineData(C, C, C)] [InlineData(C, F, F)] [InlineData(C, X, X)] [InlineData(F, F, F)] [InlineData(F, X, F)]
	[InlineData(X, X, X)]
	public void Combine_EveryPair_FollowsTheRules(Status first, Status second, Status expected)
	{
		new[] { first, second }.Combine().Should().Be(expected);
		new[] { second, first }.Combine().Should().Be(expected);
	}

	/// <summary>The commands a job accepts, for every status.</summary>
	[Theory]
	[InlineData(P, true, false, true, false)]
	[InlineData(R, true, false, true, false)]
	[InlineData(S, false, true, true, false)]
	[InlineData(C, false, false, false, true)]
	[InlineData(F, false, true, true, true)]
	[InlineData(X, false, false, false, true)]
	public void Commands_EveryStatus_AreJudged(Status status, bool pause, bool resume, bool stop, bool delete)
	{
		(status.CanPause, status.CanResume, status.CanStop, status.CanDelete).Should()
			.Be((pause, resume, stop, delete));
	}

	/// <summary>The first places of the queue have them: runs by order, then their jobs.</summary>
	[Fact]
	public void Placed_TakesTheFirstWaitingOrRunningJobs()
	{
		var first = Run(2, R, S, P);
		var second = Run(1, F, P);
		var out_ = Run(null, P);

		var placed = Queue.Placed([first, second, out_], 2);

		placed.Should().Equal(second.Jobs[1], first.Jobs[0]);
	}

	/// <summary>A job that is being paused or stopped takes no place.</summary>
	[Fact]
	public void Placed_SkippedJob_GivesItsPlaceAway()
	{
		var run = Run(1, R, P, P);

		var placed = Queue.Placed([run], 2, job => job == run.Jobs[0]);

		placed.Should().Equal(run.Jobs[1], run.Jobs[2]);
	}

	/// <summary>The named items move together, in the order given, to just before <c>before</c>.</summary>
	[Theory]
	[InlineData("CD", "A", "CDAB")]
	[InlineData("DC", "A", "DCAB")]
	[InlineData("A", null, "BCDA")]
	[InlineData("AD", "C", "BADC")]
	[InlineData("DD", "B", "ADBC")]
	public void Move_Queued_Reorders(string moved, string? before, string expected)
	{
		var items = new List<char>("ABCD");

		var outcome = Queue.Move(items, c => c.ToString(), [.. moved.Select(c => c.ToString())], before, _ => true);

		outcome.Should().Be(Outcome.Accepted);
		new string([.. items]).Should().Be(expected);
	}

	/// <summary>All or nothing: an unknown or placeless item, or a target among the moved, leaves the list as it is.</summary>
	[Theory]
	[InlineData("AZ", null, Outcome.NotFound)]
	[InlineData("A", "Z", Outcome.NotFound)]
	[InlineData("BX", null, Outcome.NotAllowed)]
	[InlineData("A", "X", Outcome.NotAllowed)]
	[InlineData("AB", "A", Outcome.NotAllowed)]
	public void Move_BadItem_MovesNothing(string moved, string? before, Outcome expected)
	{
		var items = new List<char>("AXBC");

		var outcome = Queue.Move(items, c => c.ToString(), [.. moved.Select(c => c.ToString())], before, c => c != 'X');

		outcome.Should().Be(expected);
		new string([.. items]).Should().Be("AXBC");
	}

	/// <summary>A run takes its status and warnings from its jobs; a moved job is renumbered.</summary>
	[Fact]
	public void Workflow_DerivesStatusAndKeepsJobsInQueueOrder()
	{
		var run = Run(1, C, F, P);
		run.Status.Should().Be(Status.Pending);
		var (a, b, c) = (run.Jobs[0], run.Jobs[1], run.Jobs[2]);

		run.Move([c.Name], a.Name).Should().Be(Outcome.NotAllowed, "a complete job has no place in the queue");
		run.Move([c.Name], null).Should().Be(Outcome.Accepted);
		run.Remove(a);

		run.Jobs.Should().Equal(b, c);
		c.Order.Should().BeGreaterThan(b.Order);
		run.Status.Should().Be(Status.Pending);
	}

	private static Workflow Run(long? order, params Status[] statuses)
	{
		var run = new Workflow("run", "test", new object()) { Order = order };
		foreach (var status in statuses) run.Add(new Job($"j{run.Jobs.Count}", "test")).Status = status;
		return run;
	}
}
