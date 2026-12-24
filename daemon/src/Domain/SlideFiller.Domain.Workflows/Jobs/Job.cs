/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Workflows
 * File: Job.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Shared;

namespace SlideFiller.Domain.Workflows.Jobs;

/// <summary>One unit of work of a run.</summary>
public class Job(string name, string kind)
{
	/// <summary>Identifier.</summary>
	public string Name { get; } = name;

	/// <summary>What kind of work it is.</summary>
	public string Kind { get; } = kind;

	/// <summary>Where it stands.</summary>
	public Status Status { get; internal set; }

	/// <summary>Position in its run; a smaller number comes first, and numbers may have gaps.</summary>
	public long Order { get; internal set; }

	/// <summary>1, plus one for every resume.</summary>
	public int Attempt { get; internal set; } = 1;

	/// <summary>How many things went wrong without failing it.</summary>
	public int Warnings { get; internal set; }

	/// <summary>When it ended; <see langword="null" /> while it has not.</summary>
	public DateTimeOffset? Finished { get; internal set; }

	/// <summary>Why it is <see cref="Control.Status.Failed" />.</summary>
	public Problem? Error { get; internal set; }

	/// <summary>How far it is, from its state.</summary>
	public virtual JobProgress Progress => JobProgress.None;

	internal void Enter(Status status, DateTimeOffset now, Problem? error = null)
	{
		Status = status;
		Finished = status.IsOver ? now : null;
		Error = status == Status.Failed ? error : null;
	}

	internal void Resume()
	{
		Attempt++;
		Enter(Status.Pending, default);
	}
}

/// <summary>A job with a state of type <typeparamref name="TState" />, from which it goes on.</summary>
public sealed class Job<TState>(string name, string kind, Func<TState, JobProgress>? describe = null) : Job(name, kind)
	where TState : struct
{
	/// <summary>What was last saved.</summary>
	public TState State { get; internal set; }

	/// <inheritdoc />
	public override JobProgress Progress => Describe(State);

	/// <summary>Gets how far a state is.</summary>
	public JobProgress Describe(TState state)
	{
		return describe?.Invoke(state) ?? JobProgress.None;
	}
}

/// <summary>Address of a job: its run and itself.</summary>
public readonly record struct JobRef(string Workflow, string Job);
