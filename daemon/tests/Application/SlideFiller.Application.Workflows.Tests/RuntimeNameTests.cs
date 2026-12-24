/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Workflows.Tests
 * File: RuntimeNameTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text;
using FluentAssertions;
using NSubstitute;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Domain.Workflows.Control;
using Xunit;

namespace SlideFiller.Application.Workflows.Tests;

/// <summary>Tests of runs being known by their name.</summary>
public sealed class RuntimeNameTests
{
	/// <summary>A name is taken however it is cased or composed, and by any name with the same folder.</summary>
	[Theory]
	[InlineData("Đợt 1", "đợt 1")]
	[InlineData("Đợt 1", "Đợt 1", true)]
	[InlineData("a?b", "a*b")]
	[InlineData("run.", "run")]
	public async Task StartAsync_NameAlreadyThere_IsRefused(string first, string second, bool decomposed = false)
	{
		var host = new Host();
		await host.StartAs(first, "a");

		var act = () => host.StartAs(decomposed ? second.Normalize(NormalizationForm.FormD) : second, "a");

		await act.Should().ThrowAsync<InvalidOperationException>();
		host.Store.Runs.Should().ContainSingle();
	}

	/// <summary>Of two starts of one name at once exactly one succeeds.</summary>
	[Fact]
	public async Task StartAsync_SameNameAtOnce_OneSucceeds()
	{
		for (var round = 0; round < 50; round++)
		{
			var host = new Host();
			using var together = new Barrier(2);

			var outcomes = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Task.Run(async () =>
			{
				together.SignalAndWait();
				try
				{
					await host.StartAs("same", "a");
					return true;
				}
				catch (InvalidOperationException)
				{
					return false;
				}
			})));

			outcomes.Should().ContainSingle(started => started);
		}
	}

	/// <summary>A deleted run keeps its name until its row is gone, and the next one is left alone.</summary>
	[Fact]
	public async Task DeleteAsync_StoreStillBusy_NameIsTakenUntilItIsDone()
	{
		var host = new Host(1);
		var run = await host.StartAs("same", "a");
		host.Runtime.Stop(["same"]);
		await CleanUps(run, 1);
		var gate = host.Store.DeleteGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		var deletion = host.Runtime.DeleteAsync(["same"]);
		host.Runtime.IsTaken("SAME").Should().BeTrue();
		var early = () => host.StartAs("same", "a");
		await early.Should().ThrowAsync<InvalidOperationException>();

		gate.SetResult();
		await deletion;
		host.Store.DeleteGate = null;
		await host.StartAs("same", "b");

		host.Store.Runs.Should().ContainSingle();
		host.Store.Jobs.Keys.Should().Equal(("same", "b"));
	}

	/// <summary>Deleting a run that waits for a place answers only when its unfinished work and its name are gone.</summary>
	[Fact]
	public async Task DeleteAsync_PendingRunStillDiscards_WaitsUntilTheNameIsFree()
	{
		var host = new Host(1);
		await host.StartAs("first", "a");
		var run = await host.StartAs("same", "a");
		run["a"].Status.Should().Be(Status.Pending);
		var gate = run["a"].DiscardGate = new TaskCompletionSource();

		var deletion = host.Runtime.DeleteAsync(["same"]);
		deletion.IsCompleted.Should().BeFalse();

		gate.SetResult();
		await deletion;
		host.Runtime.IsTaken("same").Should().BeFalse();
	}

	/// <summary>
	///     A run deleted while it still cleans up from being over is erased once, by its last clean-up. An earlier one would
	///     free the name, and the last one would then erase a new run of the same name.
	/// </summary>
	[Fact]
	public async Task DeleteAsync_RunStillCleaningUp_NameIsTakenUntilTheLastCleanUp()
	{
		var host = new Host(1);
		var run = await host.StartAs("same", "a");
		var first = run.IdleGate = new TaskCompletionSource();
		host.Runtime.Stop(["same"]);
		await CleanUps(run, 1);
		var last = new TaskCompletionSource();
		run.IdleGate = last;

		var deletion = host.Runtime.DeleteAsync(["same"]);
		first.SetResult();
		await CleanUps(run, 2);
		host.Runtime.IsTaken("same").Should().BeTrue();

		last.SetResult();
		await deletion;
		host.Runtime.IsTaken("same").Should().BeFalse();
	}

	/// <summary>A store that fails on the first of several runs leaves none of them unfinished, so the daemon can stop.</summary>
	[Fact]
	public async Task DeleteAsync_StoreFailsOnTheFirst_RuntimeStillShutsDown()
	{
		var host = new Host(0);
		await host.StartAs("one", "a");
		await host.StartAs("two", "a");
		host.Store.DeleteGate = new TaskCompletionSource();
		host.Store.DeleteGate.SetException(new IOException("disk"));

		var deletion = () => host.Runtime.DeleteAsync(["one", "two"]);

		await deletion.Should().ThrowAsync<IOException>();
		await host.Runtime.ShutdownAsync().WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
	}

	/// <summary>
	///     A root that cannot be listed or a folder that cannot be removed does not keep the others, and the logs of no
	///     known run go too.
	/// </summary>
	[Fact]
	public async Task DeleteOrphans_SomeCannotBeCleaned_RemovesTheRest()
	{
		var host = new Host(0);
		await host.StartAs("mine", "a");
		host.Files.DirectoryExists(Arg.Any<string>()).Returns(true);
		host.Files.GetDirectories("cache").Returns(_ => throw new UnauthorizedAccessException());
		string[] folders = [.. new[] { "stuck", "mine", "old" }.Select(name => Path.Combine("working", name))];
		host.Files.GetDirectories("working").Returns(folders);
		host.Files.When(files => files.DeleteDirectory(folders[0], true)).Do(_ => throw new IOException());

		host.Files.GetFiles(Path.GetTempPath()).Returns(["logs/mine.log", "logs/old.v2.log"]);

		host.Runtime.DeleteOrphans();

		host.Files.Received().DeleteDirectory(folders[2], true);
		host.Files.DidNotReceive().DeleteDirectory(folders[1], Arg.Any<bool>());
		host.Files.Received().DeleteFile("logs/old.v2.log");
		host.Files.DidNotReceive().DeleteFile("logs/mine.log");
	}

	/// <summary>A job of a deleted run is still unwinding: the answer waits for the name to be free, and nothing it tells goes out.</summary>
	[Fact]
	public async Task DeleteAsync_JobStillAtWork_NameIsTakenAndLateEventsAreDropped()
	{
		var host = new Host();
		var run = await host.StartAs("same", "a");
		var job = run["a"];
		job.Slow = true;
		await host.Until(() => job.Running);

		var deletion = host.Runtime.DeleteAsync(["same"]);
		host.Runtime.IsTaken("same").Should().BeTrue();
		deletion.IsCompleted.Should().BeFalse();

		job.Unwind();
		await deletion;
		job.Tell(new WorkflowDeleted("late"));

		host.Runtime.IsTaken("same").Should().BeFalse();
		host.Events.All.Should().NotContain(new WorkflowDeleted("late"));
	}

	// A clean-up publishes no event, so nothing would wake Host.Until.
	private static async Task CleanUps(TestWorkflow run, int count)
	{
		using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
		while (run.Idles.Count < count) await Task.Delay(5, timeout.Token);
	}
}
