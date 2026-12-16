/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: Job.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Workflows.Models;
using DomainJob = SlideGenerator.Domain.Workflows.Jobs.Job;
using DomainJobs = SlideGenerator.Domain.Workflows.Jobs;

namespace SlideGenerator.Application.Workflows.Services;

/// <summary>
///     A job while the system runs: the live object around the Domain <see cref="DomainJob" /> that adds the work
///     itself. Only the job writes its state; only its workflow writes its status. Derive from
///     <see cref="Job{TState}" />.
/// </summary>
/// <param name="model">The business state of the job.</param>
public abstract class Job(DomainJob model)
{
	/// <summary>The business state of the job.</summary>
	public DomainJob Model { get; } = model;

	/// <summary>The workflow that owns the job.</summary>
	public Workflow Workflow { get; internal set; } = null!;

	/// <summary>The job's position in its workflow.</summary>
	public int Index => Model.Index;

	/// <summary>The persisted discriminator of the job type.</summary>
	public string Kind => Model.Kind;

	/// <summary>The job's status. Set only by the owning workflow.</summary>
	public DomainJobs.JobStatus Status => Workflow.StatusOf(this);

	/// <summary>Why the job failed, when it did since the process started.</summary>
	public string? Error { get; internal set; }

	/// <summary>Whether the job takes a slot of the shared gate while it runs.</summary>
	public virtual bool UsesGate => true;

	/// <summary>The progress clients can show, derived from the current state.</summary>
	public virtual DomainJobs.JobProgress Progress => Model.Progress;

	/// <summary>The type of the saved state, or <see langword="null" /> when the job keeps none.</summary>
	public virtual Type? StateType => null;

	/// <summary>The saved state boxed, or <see langword="null" /> when the job keeps none.</summary>
	public virtual object? BoxedState => null;

	/// <summary>Puts back a state that was persisted; used only when a stored workflow is restored.</summary>
	/// <param name="state">A boxed <see cref="StateType" />.</param>
	public virtual void Restore(object state)
	{
	}

	/// <summary>The work. It resumes from its state when <see cref="JobRun.IsRecovery" /> is set.</summary>
	/// <param name="run">What the job sees of its workflow.</param>
	/// <param name="ct">Cancelled on pause and on stop; the job lets <see cref="OperationCanceledException" /> escape.</param>
	public abstract Task RunAsync(JobRun run, CancellationToken ct);

	/// <summary>Called when the workflow is stopped: drops the partial work the job left behind.</summary>
	/// <param name="run">What the job sees of its workflow.</param>
	public virtual ValueTask DiscardAsync(JobRun run)
	{
		return default;
	}

	/// <summary>Takes a snapshot of the job.</summary>
	public JobView ToView()
	{
		var progress = Progress;
		return new JobView(Index, Kind, Status, progress.Phase, progress.Current, progress.Total, progress.Output, Error);
	}
}

/// <summary>A job whose restart point is a small value saved as it makes progress.</summary>
/// <typeparam name="TState">The state; it must serialize through the state codec.</typeparam>
public abstract class Job<TState> : Job where TState : struct
{
	private readonly Lock _stateLock = new();

	/// <summary>Creates the job around a new Domain model.</summary>
	/// <param name="kind">The persisted discriminator of the job type.</param>
	/// <param name="describe">Describes a state for clients; <see langword="null" /> reports nothing.</param>
	protected Job(string kind, Func<TState, DomainJobs.JobProgress>? describe = null)
		: base(new DomainJobs.Job<TState>(kind, describe))
	{
	}

	/// <summary>The business state of the job.</summary>
	public new DomainJobs.Job<TState> Model => (DomainJobs.Job<TState>)base.Model;

	/// <summary>The last saved state.</summary>
	public TState State
	{
		get
		{
			lock (_stateLock)
			{
				return Model.State;
			}
		}
	}

	/// <inheritdoc />
	public override DomainJobs.JobProgress Progress => Model.Describe(State);

	/// <inheritdoc />
	public override Type? StateType => typeof(TState);

	/// <inheritdoc />
	public override object? BoxedState => State;

	/// <inheritdoc />
	public override void Restore(object state)
	{
		lock (_stateLock)
		{
			Model.State = (TState)state;
		}
	}

	/// <summary>Sets the state and has the runner persist it and publish the progress.</summary>
	/// <param name="state">The new state.</param>
	/// <param name="durable">Write it now instead of queueing it.</param>
	protected async Task SaveAsync(TState state, bool durable = false)
	{
		lock (_stateLock)
		{
			Model.State = state;
		}

		if (Workflow.Runner is { } runner)
			await runner.SavedAsync(this, Model.Describe(state), durable).ConfigureAwait(false);
	}

	/// <summary>Publishes a progress event for a state without saving it.</summary>
	/// <param name="state">The state to show.</param>
	protected void Show(TState state)
	{
		Workflow.Runner?.Shown(this, Model.Describe(state));
	}
}