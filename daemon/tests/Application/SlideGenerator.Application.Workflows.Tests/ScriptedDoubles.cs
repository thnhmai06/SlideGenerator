/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows.Tests
 * File: ScriptedDoubles.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Workflows.Models;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;
using Job = SlideGenerator.Application.Workflows.Services.Job;
using Workflow = SlideGenerator.Application.Workflows.Services.Workflow;

namespace SlideGenerator.Application.Workflows.Tests;

/// <summary>A workflow that counts how often each of its hooks ran.</summary>
public sealed class HookedWorkflow() : Workflow(WorkflowId.New(), "hooked", "test", new object())
{
	private int _ended;
	private int _finished;
	private int _starting;

	/// <summary>How many times <c>OnRunStartingAsync</c> ran.</summary>
	public int Starting => Volatile.Read(ref _starting);

	/// <summary>How many times <c>OnRunEndedAsync</c> ran.</summary>
	public int Ended => Volatile.Read(ref _ended);

	/// <summary>How many times <c>OnFinishedAsync</c> ran.</summary>
	public int Finishes => Volatile.Read(ref _finished);

	/// <summary>Adds a job.</summary>
	public TJob Put<TJob>(TJob job, Job[]? after = null) where TJob : Job
	{
		return Add(job, after);
	}

	/// <inheritdoc />
	public override ValueTask OnRunStartingAsync(CancellationToken ct)
	{
		Interlocked.Increment(ref _starting);
		return default;
	}

	/// <inheritdoc />
	public override ValueTask OnRunEndedAsync()
	{
		Interlocked.Increment(ref _ended);
		return default;
	}

	/// <inheritdoc />
	public override ValueTask OnFinishedAsync()
	{
		Interlocked.Increment(ref _finished);
		return default;
	}
}

/// <summary>A job whose state describes itself as the phase <c>phase</c> of 10 units, and that exposes Save and Show.</summary>
public sealed class DescribedJob(Func<DescribedJob, CancellationToken, Task> body) : LoggedJob<Counter>(
	"test.described",
	state => new JobProgress("phase", state.Value, 10, null))
{
	/// <summary>Saves a state through the protected API.</summary>
	public Task Save(int value, bool durable)
	{
		return SaveAsync(new Counter(value), durable);
	}

	/// <summary>Shows a state through the protected API.</summary>
	public void ShowValue(int value)
	{
		Show(new Counter(value));
	}

	/// <inheritdoc />
	protected override Task RunAsync(LoggedRun run, CancellationToken ct)
	{
		return body(this, ct);
	}
}

/// <summary>Job bodies shared by the runner tests.</summary>
public static class Bodies
{
	/// <summary>
	///     Signals <see cref="TestJob.Started" />, waits for the run to be cancelled, then holds the unwind until
	///     <paramref name="unwind" /> completes, so a test controls when the run ends.
	/// </summary>
	public static Func<TestJob, LoggedRun, CancellationToken, Task> BlockUntil(TaskCompletionSource unwind)
	{
		return async (self, _, ct) =>
		{
			self.Started.TrySetResult();
			try
			{
				await Task.Delay(Timeout.Infinite, ct).ConfigureAwait(false);
			}
			catch (OperationCanceledException)
			{
				await unwind.Task.ConfigureAwait(false);
				throw;
			}
		};
	}

	/// <summary>Blocks until cancelled on the first run and returns at once when it recovers.</summary>
	public static Func<TestJob, LoggedRun, CancellationToken, Task> BlockThenFinish()
	{
		return (self, run, ct) => run.IsRecovery ? Task.CompletedTask : self.BlockAsync(ct);
	}
}