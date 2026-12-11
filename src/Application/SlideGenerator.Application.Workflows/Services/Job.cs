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

using Microsoft.Extensions.Logging;
using SlideGenerator.Application.Workflows.Messages;
using SlideGenerator.Application.Workflows.Models;
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Application.Workflows.Services;

/// <summary>
///     One unit of work inside a <see cref="Workflow" />. Only the job writes its state; only its workflow writes
///     its <see cref="Status" />. Derive from <see cref="Job{TState}" />.
/// </summary>
public abstract class Job
{
	private readonly Lock _lock = new();

	internal Job()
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

	internal IReadOnlyList<Job> Dependencies { get; set; } = [];

	internal Func<bool>? Condition { get; set; }

	/// <summary>Whether the job takes a slot of the shared gate while it runs.</summary>
	internal virtual bool UsesGate => true;

	/// <summary>The progress clients can show, derived from the current state.</summary>
	internal abstract JobProgress Progress { get; }

	/// <summary>The work. It resumes from its state when <see cref="JobRun.IsRecovery" /> is set.</summary>
	/// <param name="run">What the job sees of its workflow.</param>
	/// <param name="ct">Cancelled on pause and on stop; the job lets <see cref="OperationCanceledException" /> escape.</param>
	protected internal abstract Task RunAsync(JobRun run, CancellationToken ct);

	/// <summary>Called when the workflow is stopped: drops the partial work the job left behind.</summary>
	/// <param name="logger">The workflow's logger.</param>
	protected internal virtual ValueTask DiscardAsync(ILogger logger)
	{
		return default;
	}

	internal abstract string WriteState(IStateCodec codec);

	internal abstract void ReadState(IStateCodec codec, string json);

	internal JobRecord ToRecord(WorkflowContext context)
	{
		return new JobRecord(Workflow.Id, Index, Kind, Status, WriteState(context.Codec), context.Clock.GetUtcNow());
	}

	internal JobView ToView()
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

	internal override JobProgress Progress => Describe(State);

	/// <summary>Describes a state for clients. The default reports nothing.</summary>
	/// <param name="state">The state to describe.</param>
	protected virtual JobProgress Describe(TState state)
	{
		return JobProgress.None;
	}

	/// <summary>Sets the state, persists it and publishes a progress event.</summary>
	/// <param name="state">The new state.</param>
	/// <param name="durable">Write it now instead of queueing it.</param>
	protected async Task SaveAsync(TState state, bool durable = false)
	{
		lock (_stateLock)
		{
			_state = state;
		}

		var context = Workflow.Context;
		var record = ToRecord(context);
		if (durable)
			await context.Store.SaveNowAsync(record).ConfigureAwait(false);
		else
			context.Store.Save(record);

		Publish(state, context);
	}

	/// <summary>Publishes a progress event for a state without saving it.</summary>
	/// <param name="state">The state to show.</param>
	protected void Show(TState state)
	{
		Publish(state, Workflow.Context);
	}

	internal override string WriteState(IStateCodec codec)
	{
		return codec.Write(State);
	}

	internal override void ReadState(IStateCodec codec, string json)
	{
		if (json.Length == 0)
			return;

		var state = codec.Read<TState>(json);
		lock (_stateLock)
		{
			_state = state;
		}
	}

	private void Publish(TState state, WorkflowContext context)
	{
		var progress = Describe(state);
		context.Events.Publish(new JobProgressed(Workflow.Id, Index, progress.Phase, progress.Current, progress.Total));
	}
}
