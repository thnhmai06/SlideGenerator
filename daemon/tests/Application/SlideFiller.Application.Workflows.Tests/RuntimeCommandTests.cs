/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Workflows.Tests
 * File: RuntimeCommandTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using NSubstitute;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Domain.Workflows.Workflows;
using SlideFiller.Shared;
using Xunit;
using static SlideFiller.Application.Workflows.Tests.Host;

namespace SlideFiller.Application.Workflows.Tests;

/// <summary>Commands, places and interruptions of the one scheduler.</summary>
public sealed class RuntimeCommandTests
{
	private static readonly Problem Broken = new UnexpectedProblem("broken");

	/// <summary>Only as many jobs as there are places run; the others wait.</summary>
	[Fact]
	public async Task Start_MoreJobsThanPlaces_FirstOnesRun()
	{
		var host = new Host();

		var run = await host.Start("A", "B", "C");

		Letters(run).Should().Be("RRP");
		run.Status.Should().Be(Status.Running);
		host.Store.Jobs.Values.Select(j => j.Status).Should()
			.BeEquivalentTo([Status.Running, Status.Running, Status.Pending]);
	}

	/// <summary>Every command on a job of every status.</summary>
	[Theory]
	[InlineData(Status.Pending, "pause", Outcome.Accepted)]
	[InlineData(Status.Pending, "resume", Outcome.NotAllowed)]
	[InlineData(Status.Pending, "stop", Outcome.Accepted)]
	[InlineData(Status.Pending, "delete", Outcome.NotAllowed)]
	[InlineData(Status.Running, "pause", Outcome.Accepted)]
	[InlineData(Status.Running, "resume", Outcome.NotAllowed)]
	[InlineData(Status.Running, "stop", Outcome.Accepted)]
	[InlineData(Status.Running, "delete", Outcome.NotAllowed)]
	[InlineData(Status.Paused, "pause", Outcome.NotAllowed)]
	[InlineData(Status.Paused, "resume", Outcome.Accepted)]
	[InlineData(Status.Paused, "stop", Outcome.Accepted)]
	[InlineData(Status.Paused, "delete", Outcome.NotAllowed)]
	[InlineData(Status.Complete, "pause", Outcome.NotAllowed)]
	[InlineData(Status.Complete, "resume", Outcome.NotAllowed)]
	[InlineData(Status.Complete, "stop", Outcome.NotAllowed)]
	[InlineData(Status.Complete, "delete", Outcome.Accepted)]
	[InlineData(Status.Failed, "pause", Outcome.NotAllowed)]
	[InlineData(Status.Failed, "resume", Outcome.Accepted)]
	[InlineData(Status.Failed, "stop", Outcome.Accepted)]
	[InlineData(Status.Failed, "delete", Outcome.Accepted)]
	[InlineData(Status.Cancelled, "pause", Outcome.NotAllowed)]
	[InlineData(Status.Cancelled, "resume", Outcome.NotAllowed)]
	[InlineData(Status.Cancelled, "stop", Outcome.NotAllowed)]
	[InlineData(Status.Cancelled, "delete", Outcome.Accepted)]
	public async Task Command_EveryStatus_IsJudged(Status status, string command, Outcome expected)
	{
		var host = new Host(1);
		var run = await host.Start("first", "X");
		var job = run["X"];
		if (status != Status.Pending)
		{
			host.Pause(run, "first");
			await job.Started();
		}

		switch (status)
		{
			case Status.Paused: host.Pause(run, "X"); break;
			case Status.Complete: job.Complete(); break;
			case Status.Failed: job.Fail(Broken); break;
			case Status.Cancelled: host.Stop(run, "X"); break;
		}

		await host.Becomes(job, status);

		var outcome = command switch
		{
			"pause" => host.Pause(run, "X"),
			"resume" => host.Resume(run, "X"),
			"stop" => host.Stop(run, "X"),
			_ => await host.Delete(run, "X")
		};

		outcome.Should().Be(expected);
	}

	/// <summary>Items are judged one by one and answered in request order.</summary>
	[Fact]
	public async Task Commands_List_JudgesEachItem()
	{
		var host = new Host(1);
		var run = await host.Start("A", "B");
		var other = await host.Start("C");

		var outcomes = host.Runtime.PauseJobs(
		[
			new JobRef(run.Name, "missing"), host.Ref(run, "A"), new JobRef(other.Name, run["B"].Name),
			new JobRef("missing", run["B"].Name)
		]);

		outcomes.Should().Equal(Outcome.NotFound, Outcome.Accepted, Outcome.NotFound, Outcome.NotFound);
		host.Runtime.Pause(["missing", other.Name]).Should().Equal(Outcome.NotFound, Outcome.Accepted);
		host.Runtime.Resume([other.Name, other.Name]).Should().Equal(Outcome.Accepted, Outcome.NotAllowed);
	}

	/// <summary>The example of the two places: C is moved to the top, B gives its place up and takes it back.</summary>
	[Fact]
	public async Task Reorder_LowerJob_GivesItsPlaceUp()
	{
		var host = new Host();
		var run = await host.Start("A", "B", "C");
		var (a, b, c) = (run["A"], run["B"], run["C"]);
		await a.Started();
		await b.Started();
		await b.Save(14);

		host.Runtime.ReorderJobs(run.Name, [c.Name], a.Name).Should().Be(Outcome.Accepted);
		await c.Started();

		Letters(run).Should().Be("RRP");
		run.Jobs.Should().Equal(c, a, b);
		a.Cancelled.Should().BeFalse();
		c.Complete();
		await b.Started();
		b.Saved.Done.Should().Be(14);
		b.Attempt.Should().Be(1);
		host.Overruns.Should().BeEmpty();
	}

	/// <summary>A lower limit interrupts the last ones, a higher one starts the next ones.</summary>
	[Fact]
	public async Task Rebalance_NewLimit_AppliesAtOnce()
	{
		var host = new Host(1);
		var run = await host.Start("A", "B", "C");

		host.Places = 3;
		host.Runtime.Rebalance();
		Letters(run).Should().Be("RRR");

		host.Places = 1;
		host.Runtime.Rebalance();
		await host.Until(() => Letters(run) == "RPP");

		host.Places = 0;
		host.Runtime.Rebalance();
		Letters(run).Should().Be("RPP", "a limit below one counts as one");
	}

	/// <summary>The place is not handed on until the job that gives it up has unwound.</summary>
	[Fact]
	public async Task Yield_SlowJob_NeverMoreThanPlaces()
	{
		var host = new Host(1);
		var run = await host.Start("A", "B");
		var (a, b) = (run["A"], run["B"]);
		await a.Started();
		a.Slow = true;
		host.Pause(run, "A");
		b.Runs.Should().Be(0);
		a.Status.Should().Be(Status.Running, "it has not unwound");

		a.Unwind();

		await b.Started();
		a.Status.Should().Be(Status.Paused);
		host.Overruns.Should().BeEmpty();
	}

	/// <summary>A job that gets its place back before it has unwound still unwinds, then runs again.</summary>
	[Fact]
	public async Task Yield_PlaceBackBeforeUnwinding_RunsAgain()
	{
		var host = new Host(1);
		var run = await host.Start("A", "B");
		var (a, b) = (run["A"], run["B"]);
		await a.Started();
		a.Slow = true;

		host.Runtime.ReorderJobs(run.Name, [b.Name], a.Name);
		host.Runtime.ReorderJobs(run.Name, [a.Name], b.Name);
		a.Unwind();

		await host.Until(() => a.Runs == 2);
		Letters(run).Should().Be("RP");
		b.Runs.Should().Be(0);
	}

	/// <summary>A pause replaces a yield.</summary>
	[Fact]
	public async Task Pause_WhileYielding_EndsPaused()
	{
		var host = new Host(1);
		var run = await host.Start("A", "B");
		var (a, b) = (run["A"], run["B"]);
		await a.Started();
		a.Slow = true;
		host.Runtime.ReorderJobs(run.Name, [b.Name], a.Name);

		host.Pause(run, "A").Should().Be(Outcome.Accepted);
		a.Unwind();

		await host.Becomes(a, Status.Paused);
		a.Discards.Should().Be(0);
	}

	/// <summary>A stop replaces a pause, and a pause does not replace a stop.</summary>
	[Fact]
	public async Task Stop_WhilePausing_EndsCancelled()
	{
		var host = new Host();
		var run = await host.Start("A");
		var a = run["A"];
		await a.Started();
		a.Slow = true;

		host.Pause(run, "A");
		host.Stop(run, "A").Should().Be(Outcome.Accepted);
		host.Pause(run, "A").Should().Be(Outcome.NotAllowed);
		host.Resume(run, "A").Should().Be(Outcome.NotAllowed);
		a.Unwind();

		await host.Becomes(a, Status.Cancelled);
		a.Discards.Should().Be(1);
	}

	/// <summary>A job that finished anyway is complete; a problem during a pause fails it, during a stop does not.</summary>
	[Theory]
	[InlineData("pause", "complete", Status.Complete, 0)]
	[InlineData("stop", "complete", Status.Complete, 0)]
	[InlineData("pause", "problem", Status.Failed, 0)]
	[InlineData("stop", "problem", Status.Cancelled, 1)]
	[InlineData("pause", "throw", Status.Failed, 0)]
	public async Task Interrupted_JobThatEndsItself_IsSettledByWhatItDid(string command, string end,
		Status expected, int discards)
	{
		var host = new Host();
		var run = await host.Start("A");
		var a = run["A"];
		await a.Started();
		a.Slow = true;
		_ = command == "pause" ? host.Pause(run, "A") : host.Stop(run, "A");

		switch (end)
		{
			case "complete": a.Complete(); break;
			case "problem": a.Fail(Broken); break;
			default: a.Throw(new InvalidOperationException("broken")); break;
		}

		await host.Becomes(a, expected);
		a.Discards.Should().Be(discards);
		a.Error.Should().Be(expected == Status.Failed ? Broken : null);
	}

	/// <summary>An exception fails only its job, with the reason, and the detail goes to the log.</summary>
	[Fact]
	public async Task Run_Throws_FailsWithUnexpectedProblem()
	{
		var host = new Host();
		var run = await host.Start("A", "B");
		await run["A"].Started();

		run["A"].Throw(new InvalidOperationException("broken"));

		await host.Becomes(run["A"], Status.Failed);
		run["A"].Error.Should().Be(Broken);
		run["A"].Finished.Should().NotBeNull();
		run["B"].Status.Should().Be(Status.Running);
		run.Status.Should().Be(Status.Running);
		host.Logs.Lines.Should().Contain(line => line.EndsWith("Error broken"));
	}

	/// <summary>A problem thrown from deep inside a job stays that problem.</summary>
	[Fact]
	public async Task Run_ThrowsAProblem_FailsWithThatProblem()
	{
		var host = new Host();
		var run = await host.Start("A");
		await run["A"].Started();

		run["A"].Throw(new ProblemException(new TestProblem()));

		await host.Becomes(run["A"], Status.Failed);
		run["A"].Error.Should().Be(new TestProblem());
	}

	private sealed record TestProblem : Problem
	{
		public override string Message => "told";
	}

	/// <summary>Whoever is told that a job failed or was paused can resume it at once, and it runs once more.</summary>
	[Theory]
	[InlineData(Status.Failed)]
	[InlineData(Status.Paused)]
	public async Task Resume_AsSoonAsTheStatusIsTold_RunsAgain(Status status)
	{
		var host = new Host();
		var run = await host.Start("A", "B");
		var a = run["A"];
		await a.Started();
		var told = false;
		var outcome = new TaskCompletionSource<Outcome>(TaskCreationOptions.RunContinuationsAsynchronously);
		host.Events.Published = @event =>
		{
			if (told || @event is not JobChanged changed || changed.Job.Name != a.Name || changed.Job.Status != status)
				return;
			told = true;
			var answer = host.Resume(run, "A");
			outcome.SetResult(answer);
		};

		if (status == Status.Failed) a.Fail(Broken);
		else host.Pause(run, "A");

		await a.Started();
		// The job can run again before Resume has returned to the publisher.
		(await outcome.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken)).Should().Be(Outcome.Accepted);
		a.Status.Should().Be(Status.Running);
		a.Runs.Should().Be(2);
		Letters(run).Should().Be("RR");
	}

	/// <summary>
	///     A client numbers the jobs of a new queue by their position and takes the number of every later row. Both must
	///     agree with the runtime, also when some jobs ended and a failed one keeps its position.
	/// </summary>
	[Fact]
	public async Task ReorderJobs_AfterSomeEnded_TellsTheNumbersTheyHave()
	{
		var host = new Host(1);
		var run = await host.Start("A", "B", "C", "D", "E");
		await run["A"].Started();
		run["A"].Complete();
		await run["B"].Started();
		run["B"].Fail(Broken);
		await host.Becomes(run["B"], Status.Failed);
		host.Events.Clear();

		host.Runtime.ReorderJobs(run.Name, [run["E"].Name], run["C"].Name).Should().Be(Outcome.Accepted);

		var numbers = new Dictionary<string, long?>();
		foreach (var @event in host.Events.All)
			if (@event is JobsReordered reordered)
				for (var i = 0; i < reordered.Jobs.Count; i++) numbers[reordered.Jobs[i]] = i + 1;
			else if (@event is JobChanged changed) numbers[changed.Job.Name] = changed.Job.Order;
		var jobs = host.Runtime.List().Single().Jobs;
		foreach (var name in new[] { "C", "D", "E" })
			numbers[run[name].Name].Should().Be(jobs.Single(job => job.Name == run[name].Name).Order, name);
		host.Resume(run, "B");
		host.Runtime.List().Single().Jobs.Where(job => job.Order is not null).OrderBy(job => job.Order)
			.Select(job => job.Name).Should().Equal(run["B"].Name, run["E"].Name, run["C"].Name, run["D"].Name);
	}

	/// <summary>An idle job keeps its status until its unfinished work is dropped, and holds no place meanwhile.</summary>
	[Fact]
	public async Task Stop_IdleJob_DiscardsFirst()
	{
		var host = new Host(1);
		var run = await host.Start("A", "B", "C");
		var b = run["B"];
		var gate = b.DiscardGate = new TaskCompletionSource();

		host.Stop(run, "B").Should().Be(Outcome.Accepted);

		b.Status.Should().Be(Status.Pending);
		host.Stop(run, "B").Should().Be(Outcome.Accepted);
		host.Pause(run, "B").Should().Be(Outcome.NotAllowed);
		host.Resume(run, "B").Should().Be(Outcome.NotAllowed);
		await run["A"].Started();
		run["A"].Complete();
		await run["C"].Started();
		gate.SetResult();
		await host.Becomes(b, Status.Cancelled);
		b.Discards.Should().Be(1);
		b.Runs.Should().Be(0);
	}

	/// <summary>A failed job is gone from the store at once and from the run once its working file is dropped.</summary>
	[Fact]
	public async Task Delete_FailedJob_DiscardsThenDisappears()
	{
		var host = new Host();
		var run = await host.Start("A", "B");
		var a = run["A"];
		await a.Started();
		a.Fail(Broken);
		await host.Becomes(a, Status.Failed);
		var gate = a.DiscardGate = new TaskCompletionSource();

		(await host.Delete(run, "A")).Should().Be(Outcome.Accepted);

		host.Store.Jobs.Keys.Should().NotContain((run.Name, a.Name));
		run.Jobs.Should().Contain(a);
		host.Resume(run, "A").Should().Be(Outcome.NotAllowed);
		host.Stop(run, "A").Should().Be(Outcome.Accepted);
		gate.SetResult();
		await host.Until(() => run.Jobs.Count == 1);
		a.Discards.Should().Be(1);
		host.Events.All.OfType<JobDeleted>().Should().ContainSingle().Which.Job.Should().Be(a.Name);
	}

	/// <summary>Deleting the last job deletes the run: the job first, then the run, with its log.</summary>
	[Fact]
	public async Task Delete_LastJob_DeletesTheRun()
	{
		var host = new Host();
		var run = await host.Start("A");
		await run["A"].Started();
		run["A"].Complete();
		await host.Becomes(run["A"], Status.Complete);

		(await host.Delete(run, "A")).Should().Be(Outcome.Accepted);
		await host.Runtime.WaitIdleAsync();

		host.Store.Runs.Should().BeEmpty();
		host.Runtime.List().Should().BeEmpty();
		host.Events.All.Where(e => e is JobDeleted or WorkflowDeleted).Select(e => e.GetType()).Should()
			.Equal(typeof(JobDeleted), typeof(WorkflowDeleted));
		host.Files.Received().DeleteFile(Arg.Is<string>(path => path.EndsWith($"{run.Name}.log")));
		run.Idles.Should().Contain(true);
	}

	/// <summary>A running run is stopped first and disappears when unwound.</summary>
	[Fact]
	public async Task Delete_RunningRun_DisappearsWhenUnwound()
	{
		var host = new Host(1);
		var run = await host.Start("A", "B");
		var (a, b) = (run["A"], run["B"]);
		await a.Started();
		a.Slow = true;

		(await host.Runtime.DeleteAsync([run.Name])).Should().Equal(Outcome.Accepted);

		host.Store.Runs.Should().BeEmpty();
		host.Runtime.List().Should().ContainSingle();
		host.Runtime.Pause([run.Name]).Should().Equal(Outcome.NotAllowed);
		host.Runtime.Stop([run.Name]).Should().Equal(Outcome.Accepted);
		a.Unwind();
		await host.Runtime.WaitIdleAsync();

		host.Runtime.List().Should().BeEmpty();
		(a.Discards, b.Discards).Should().Be((1, 1));
		b.Runs.Should().Be(0);
		host.Events.All[^1].Should().BeOfType<WorkflowDeleted>();
		host.Events.All.OfType<JobDeleted>().Should().BeEmpty();
		host.Logs.Open_.Should().Be(0);
	}

	/// <summary>A resume counts an attempt and clears what ended the job; a run that left the queue goes last.</summary>
	[Fact]
	public async Task Resume_FailedRun_GoesLast()
	{
		var host = new Host(1);
		var first = await host.Start("A");
		var second = await host.Start("B");
		await first["A"].Started();
		first["A"].Fail(Broken);
		await host.Becomes(first["A"], Status.Failed);
		host.Runtime.List().Single(r => r.Name == first.Name).Order.Should().BeNull();
		host.Events.Clear();

		host.Resume(first, "A").Should().Be(Outcome.Accepted);

		var a = first["A"];
		(a.Status, a.Attempt, a.Error, a.Finished).Should().Be((Status.Pending, 2, (Problem?)null, (DateTimeOffset?)null));
		first.Attempt.Should().Be(2);
		var views = host.Runtime.List();
		views.Single(r => r.Name == first.Name).Order.Should().BeGreaterThan(views.Single(r => r.Name == second.Name).Order!.Value);
		host.Events.All.OfType<WorkflowsReordered>().Should().ContainSingle().Which.Workflows.Should()
			.Equal(second.Name, first.Name);
	}

	/// <summary>The run counts an attempt only when nothing of it was waiting or running.</summary>
	[Fact]
	public async Task Resume_RunStillWorking_KeepsItsAttempt()
	{
		var host = new Host();
		var run = await host.Start("A", "B", "C");
		host.Pause(run, "C");

		host.Resume(run, "C");
		run.Attempt.Should().Be(1);

		host.Runtime.Pause([run.Name]);
		await host.Until(() => Letters(run) == "SSS");
		host.Runtime.Resume([run.Name]);
		run.Attempt.Should().Be(2);
		run.Jobs.Select(j => j.Attempt).Should().Equal(2, 2, 3);
	}

	/// <summary>Runs move in the queue, and a higher run takes the places.</summary>
	[Fact]
	public async Task Reorder_Runs_MovesThePlaces()
	{
		var host = new Host(1);
		var first = await host.Start("A");
		var second = await host.Start("B");
		var third = await host.Start("C");

		host.Runtime.Reorder([third.Name, second.Name], first.Name).Should().Be(Outcome.Accepted);

		await host.Until(() => third["C"].Status == Status.Running);
		first["A"].Status.Should().Be(Status.Pending);
		host.Events.All.OfType<WorkflowsReordered>().Last().Workflows.Should().Equal(third.Name, second.Name, first.Name);
		host.Runtime.Reorder(["missing"], null).Should().Be(Outcome.NotFound);
		host.Runtime.Reorder([first.Name], first.Name).Should().Be(Outcome.NotAllowed);
		host.Runtime.ReorderJobs("missing", [], null).Should().Be(Outcome.NotFound);
	}

	/// <summary>Saved and shown progress reach the listeners, the saved one only after the store has it.</summary>
	[Fact]
	public async Task SaveAndShow_PublishTheJobAndItsWarnings()
	{
		var host = new Host();
		var run = await host.Start("A");
		var a = run["A"];
		await a.Started();
		host.Events.Clear();

		a.Report(3);
		a.Report(3);
		await a.Save(4, 2);

		host.Events.All.OfType<JobChanged>().Select(e => (e.Job.Current, e.Job.Warnings)).Should()
			.Equal((3, 0), (4, 2));
		host.Events.All.Should().HaveCount(3);
		host.Events.All[^1].Should().BeOfType<WorkflowChanged>().Which.Workflow.Warnings.Should().Be(2);
		host.Store.Jobs[(run.Name, a.Name)].State.Should().Contain("4");
		host.Store.Jobs[(run.Name, a.Name)].Warnings.Should().Be(2);
	}

	/// <summary>A store that cannot write fails the job and nothing hangs.</summary>
	[Fact]
	public async Task Save_StoreThrows_FailsTheJob()
	{
		var host = new Host();
		var run = await host.Start("A");
		var a = run["A"];
		await a.Started();
		host.Store.SaveFailure = new IOException("disk");

		var act = () => a.Save(4);

		var thrown = (await act.Should().ThrowAsync<IOException>()).Which;
		a.Throw(thrown);
		await host.Becomes(a, Status.Failed);
		a.Error.Should().Be(new UnexpectedProblem("disk"));
	}

	/// <summary>A run the store rejects does not exist.</summary>
	[Fact]
	public async Task Start_StoreRejects_Throws()
	{
		var host = new Host();
		host.Store.AddFailure = new IOException("disk");

		var act = () => host.Start("A");

		await act.Should().ThrowAsync<IOException>();
		host.Runtime.List().Should().BeEmpty();
		host.Events.All.Should().BeEmpty();
		host.Runtime.IsBusy.Should().BeFalse();
	}

	/// <summary>The log tells what was done to the run, and its end is the last line.</summary>
	[Fact]
	public async Task Log_TellsTheStory()
	{
		var host = new Host(1);
		var run = await host.Start("A", "B");
		await run["A"].Started();
		run["A"].Complete();
		await run["B"].Started();
		host.Pause(run, "B");
		await host.Becomes(run["B"], Status.Paused);
		host.Resume(run, "B");
		await run["B"].Started();
		run["B"].Complete();
		await host.Runtime.WaitIdleAsync();

		host.Logs.Lines.Select(line => line[(line.LastIndexOf(' ') + 1)..]).Should().Equal(
			"WorkflowStarted", "JobStarted", "JobWaiting", "JobStarted", "JobPaused", "JobResumed", "WorkflowFinished");
		host.Logs.Lines[1].Should().StartWith("job A#1 ");
		host.Logs.Open_.Should().Be(0);
		run.Idles.Should().Equal(false, true);
	}

	/// <summary>A run whose log cannot be opened runs anyway.</summary>
	[Fact]
	public async Task Log_CannotOpen_RunGoesOn()
	{
		var host = new Host();
		host.Logs.Broken = true;

		var run = await host.Start("A");
		await run["A"].Started();
		run["A"].Complete();

		await host.Becomes(run["A"], Status.Complete);
	}

	/// <summary>A later execution waits for the clean-up of an idle run.</summary>
	[Fact]
	public async Task OnIdle_NextExecution_WaitsForIt()
	{
		var host = new Host();
		var run = await host.Start("A", "B");
		var gate = run.IdleGate = new TaskCompletionSource();
		await run["A"].Started();
		host.Runtime.Pause([run.Name]);
		await host.Until(() => Letters(run) == "SS");

		host.Resume(run, "A");

		run["A"].Status.Should().Be(Status.Running);
		run["A"].Runs.Should().Be(1, "the clean-up is not over");
		gate.SetResult();
		await run["A"].Started();
		run["A"].Runs.Should().Be(2);
	}

	/// <summary>Stopping the daemon pauses what waits or runs, waits for it, and starts nothing.</summary>
	[Fact]
	public async Task Shutdown_PausesEverything()
	{
		var host = new Host(1);
		var run = await host.Start("A", "B");
		await run["A"].Started();
		host.Runtime.IsBusy.Should().BeTrue();

		await host.Runtime.ShutdownAsync();

		Letters(run).Should().Be("SS");
		host.Runtime.IsBusy.Should().BeFalse();
		var late = await host.Start("C");
		late["C"].Status.Should().Be(Status.Pending);
		late["C"].Runs.Should().Be(0);
	}

	/// <summary>After a restart nothing goes on by itself, and order, attempts, warnings, errors and deletions stay.</summary>
	[Fact]
	public async Task Recover_RestoresWhatWasStored()
	{
		var before = new Host(1);
		var first = await before.Start("A", "B", "gone");
		var second = await before.Start("C", "D");
		await first["A"].Started();
		await first["A"].Save(5, 3);
		before.Pause(second, "D");
		before.Stop(second, "D");
		await before.Becomes(second["D"], Status.Cancelled);
		before.Runtime.Reorder([second.Name], first.Name);
		await second["C"].Started();
		second["C"].Fail(Broken);
		await first["A"].Started();
		before.Stop(first, "gone").Should().Be(Outcome.Accepted);
		await before.Becomes(first["gone"], Status.Cancelled);
		await before.Delete(first, "gone");

		var after = new Host(1, before.Store);
		await after.Runtime.RecoverAsync(CancellationToken.None);

		var runs = after.Runtime.List();
		runs.Select(r => r.Name).Should().Equal(first.Name, second.Name);
		var a = runs[0].Jobs.First();
		(a.Status, a.Current, a.Warnings).Should().Be((Status.Paused, 5, 3));
		runs[0].Jobs.Select(j => j.Name).Should().Equal(first["A"].Name, first["B"].Name);
		runs[0].Status.Should().Be(Status.Paused);
		runs[1].Status.Should().Be(Status.Failed);
		runs[1].Order.Should().BeNull();
		runs[1].Jobs[0].Error.Should().Be(Broken);
		runs[1].Jobs[0].Finished.Should().NotBeNull();
		before.Store.Jobs[(first.Name, "A")].Status.Should().Be(Status.Paused);
		after.Runtime.IsBusy.Should().BeFalse();
	}
}
