/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Workflows
 * File: Job.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Domain.Workflows.Jobs;

/// <summary>
///     One unit of work inside a <see cref="Workflow" />. Only the job writes its state; only its workflow writes
///     its <see cref="Status" />. Derive from <see cref="Job{TState}" />.
/// </summary>
public abstract class Job
{
	private readonly Lock _lock = new();

	protected Job()
	{
	}

	/// <summary>The job's position in its workflow, assigned when it is added; with the workflow id it is the key.</summary>
	public int Index { get; internal set; } = -1;

	/// <summary>The persisted discriminator of the job type, for example <c>generation.slides</c>.</summary>
	public abstract string Kind { get; }

	/// <summary>The job's status. Set only by the owning workflow.</summary>
	public JobStatus Status
	{
		get
		{
			lock (_lock)
			{
				return field;
			}
		}
		internal set
		{
			lock (_lock)
			{
				field = value;
			}
		}
	}

	/// <summary>The workflow that owns the job.</summary>
	public Workflow Workflow { get; internal set; } = null!;

	/// <summary>The jobs of the workflow that must complete before this one starts.</summary>
	public IReadOnlyList<Job> Dependencies { get; internal set; } = [];

	/// <summary>A condition checked when the dependencies are done; when false the job is skipped.</summary>
	public Func<bool>? Condition { get; internal set; }

	/// <summary>Whether the job takes a slot of the shared gate while it runs.</summary>
	public virtual bool UsesGate => true;

	/// <summary>The progress clients can show, derived from the current state.</summary>
	public abstract JobProgress Progress { get; }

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
		return new JobView(Index, Kind, Status, progress.Phase, progress.Current, progress.Total, progress.Output);
	}
}

/// <summary>A job whose restart point is a small value saved as it makes progress.</summary>
/// <typeparam name="TState">The state; it must serialize through the state codec.</typeparam>
public abstract class Job<TState> : Job where TState : struct
{
	private readonly Lock _stateLock = new();
	private TState _state;

	/// <summary>The last saved state.</summary>
	public TState State
	{
		get
		{
			lock (_stateLock)
			{
				return _state;
			}
		}
	}

	/// <inheritdoc />
	public override JobProgress Progress => Describe(State);

	/// <inheritdoc />
	public override Type? StateType => typeof(TState);

	/// <inheritdoc />
	public override object? BoxedState => State;

	/// <inheritdoc />
	public override void Restore(object state)
	{
		lock (_stateLock)
		{
			_state = (TState)state;
		}
	}

	/// <summary>Describes a state for clients. The default reports nothing.</summary>
	/// <param name="state">The state to describe.</param>
	protected virtual JobProgress Describe(TState state)
	{
		return JobProgress.None;
	}

	/// <summary>Sets the state and tells the workflow's observer to persist it and publish the progress.</summary>
	/// <param name="state">The new state.</param>
	/// <param name="durable">Write it now instead of queueing it.</param>
	protected async Task SaveAsync(TState state, bool durable = false)
	{
		lock (_stateLock)
		{
			_state = state;
		}

		if (Workflow.Observer is { } observer)
			await observer.SavedAsync(this, Describe(state), durable).ConfigureAwait(false);
	}

	/// <summary>Publishes a progress event for a state without saving it.</summary>
	/// <param name="state">The state to show.</param>
	protected void Show(TState state)
	{
		Workflow.Observer?.Shown(this, Describe(state));
	}
}
