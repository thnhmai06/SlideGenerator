/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Workflows
 * File: Job.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Application.Logging.Ports;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Application.Workflows.Models;
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Shared;
using DomainJob = SlideFiller.Domain.Workflows.Jobs.Job;

namespace SlideFiller.Application.Workflows.Services;

/// <summary>
///     The live form of a domain job. It only does its work: the <see cref="Services.Runtime" /> decides when it runs and
///     writes its status.
/// </summary>
public abstract class Job(DomainJob model)
{
	/// <summary>The domain job.</summary>
	public DomainJob Model { get; } = model;

	/// <summary>The run the job belongs to.</summary>
	public Workflow Workflow { get; internal set; } = null!;

	/// <summary>Name; it tells the job from the others of its run.</summary>
	public string Name => Model.Name;

	/// <summary>What kind of work it is.</summary>
	public string Kind => Model.Kind;

	/// <summary>Where it stands.</summary>
	public Status Status => Model.Status;

	/// <summary>1, plus one for every resume.</summary>
	public int Attempt => Model.Attempt;

	/// <summary>How many things went wrong without failing it, as last saved.</summary>
	public int Warnings => Model.Warnings;

	/// <summary>When it ended.</summary>
	public DateTimeOffset? Finished => Model.Finished;

	/// <summary>Why it is <see cref="Domain.Workflows.Control.Status.Failed" />.</summary>
	public Problem? Error => Model.Error;

	/// <summary>The log of the run, at this job.</summary>
	protected internal ILog Log => Workflow.LogOf(this);

	#region Run state

	// Everything here is read and written under the lock of the runtime.

	internal LiveRun? Run { get; set; }

	internal Execution? Execution { get; set; }

	// Held while an event of the job goes out and while its execution ends, so none goes out after the end. The lock of
	// the runtime is not taken for it: live progress must not wait for the queue.
	internal Lock Announcing { get; } = new();

	internal bool Ran { get; set; }

	internal bool Waiting { get; set; }

	internal bool Deleting { get; set; }

	internal JobProgress Shown { get; set; } = JobProgress.None;

	internal int ShownWarnings { get; set; }

	internal JobView? Published { get; set; }

	// Puts what is shown back to what is saved.
	internal void Reset()
	{
		Shown = Model.Progress;
		ShownWarnings = Model.Warnings;
	}

	internal JobView ToView()
	{
		return new JobView(Name, Kind, Status, Status.IsQueued ? Model.Order : null, Finished, Attempt, ShownWarnings,
			Error, Shown.Current, Shown.Total);
	}

	internal virtual string WriteState(IStateCodec codec)
	{
		return "{}";
	}

	internal virtual void ReadState(IStateCodec codec, string state)
	{
	}

	#endregion

	/// <summary>Publishes an event about the work under way; from a job that is not at work it goes nowhere.</summary>
	protected void Announce(Event @event)
	{
		Workflow.Runtime?.Announce(this, @event);
	}

	/// <summary>Does the work, going on from what was saved.</summary>
	/// <returns><see langword="null" /> when the work is done, otherwise why it cannot go on.</returns>
	public abstract Task<Problem?> RunAsync(CancellationToken ct);

	/// <summary>
	///     Puts right what a process that died left half done. Called once at start-up, before anything else is asked of
	///     the job.
	/// </summary>
	public virtual Task RecoverAsync()
	{
		return Task.CompletedTask;
	}

	/// <summary>Drops the unfinished work.</summary>
	public virtual Task DiscardAsync()
	{
		return Task.CompletedTask;
	}
}

/// <summary>A job that goes on from a saved state of type <typeparamref name="TState" />.</summary>
public abstract class Job<TState> : Job where TState : struct
{
	/// <summary>Creates the job.</summary>
	protected Job(string name, string kind, Func<TState, JobProgress>? describe = null)
		: base(new Domain.Workflows.Jobs.Job<TState>(name, kind, describe))
	{
	}

	/// <summary>The domain job.</summary>
	public new Domain.Workflows.Jobs.Job<TState> Model => (Domain.Workflows.Jobs.Job<TState>)base.Model;

	/// <summary>What was last saved.</summary>
	public TState State => Model.State;

	internal override string WriteState(IStateCodec codec)
	{
		return codec.Write(State);
	}

	internal override void ReadState(IStateCodec codec, string state)
	{
		Model.State = codec.Read<TState>(state);
		Ran = !EqualityComparer<TState>.Default.Equals(State, default);
	}

	/// <summary>Stores a new state, then tells it.</summary>
	/// <exception cref="Exception">The store cannot write.</exception>
	protected Task SaveAsync(TState state, int warnings)
	{
		return Workflow.Runtime!.SaveAsync(this, state, warnings);
	}

	/// <summary>Stores a new state without telling it, for one that is only needed when the process dies now.</summary>
	/// <exception cref="Exception">The store cannot write.</exception>
	protected Task StoreAsync(TState state)
	{
		return Workflow.Runtime!.SaveAsync(this, state, Warnings, false);
	}

	/// <summary>Tells a state without storing it.</summary>
	protected void Show(TState state, int warnings)
	{
		Workflow.Runtime!.Show(this, Model.Describe(state), warnings);
	}
}
