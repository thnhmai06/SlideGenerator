/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: LoggedJob.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Workflows.Models;
using SlideGenerator.Domain.Workflows.Jobs;

namespace SlideGenerator.Application.Workflows.Services;

/// <summary>
///     A <see cref="Job{TState}" /> that logs: the plain job knows no logger, so the runner hands this one a
///     <see cref="LoggedRun" /> and the job works with that.
/// </summary>
/// <typeparam name="TState">The state; it must serialize through the state codec.</typeparam>
public abstract class LoggedJob<TState> : Job<TState> where TState : struct
{
	/// <inheritdoc />
	protected LoggedJob(string kind, Func<TState, JobProgress>? describe = null) : base(kind, describe)
	{
	}

	/// <inheritdoc />
	public sealed override Task RunAsync(JobRun run, CancellationToken ct)
	{
		return RunAsync((LoggedRun)run, ct);
	}

	/// <inheritdoc />
	public sealed override ValueTask DiscardAsync(JobRun run)
	{
		return DiscardAsync((LoggedRun)run);
	}

	/// <inheritdoc cref="Job.RunAsync" />
	protected abstract Task RunAsync(LoggedRun run, CancellationToken ct);

	/// <inheritdoc cref="Job.DiscardAsync" />
	protected virtual ValueTask DiscardAsync(LoggedRun run)
	{
		return default;
	}
}
