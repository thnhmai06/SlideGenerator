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
///     The business model of one unit of work inside a <see cref="Workflow" />. Only the job writes its state; only
///     its workflow writes its <see cref="Status" />. A job that keeps no state uses this type directly; one that
///     does uses <see cref="Job{TState}" />.
/// </summary>
/// <param name="kind">The persisted discriminator of the job type, for example <c>generation.slides</c>.</param>
public class Job(string kind)
{
	/// <summary>The job's position in its workflow, assigned when it is added; with the workflow id it is the key.</summary>
	public int Index { get; internal set; } = -1;

	/// <summary>The persisted discriminator of the job type.</summary>
	public string Kind { get; } = kind;

	/// <summary>The job's status. Set only by the owning workflow.</summary>
	public JobStatus Status { get; internal set; }

	/// <summary>The workflow that owns the job.</summary>
	public Workflow Workflow { get; internal set; } = null!;

	/// <summary>The jobs of the workflow that must complete before this one starts.</summary>
	public IReadOnlyList<Job> Dependencies { get; internal set; } = [];

	/// <summary>A condition checked when the dependencies are done; when false the job is skipped.</summary>
	public Func<bool>? Condition { get; internal set; }

	/// <summary>Whether the job can never start, because a job it depends on was cancelled or skipped.</summary>
	public bool IsOrphan => Status is (JobStatus.Pending or JobStatus.Paused or JobStatus.Failed) &&
	                        Dependencies.Any(job => job.Status is JobStatus.Cancelled or JobStatus.Skipped);

	/// <summary>The progress clients can show, derived from the current state.</summary>
	public virtual JobProgress Progress => JobProgress.None;
}

/// <summary>A job whose restart point is a small value it saves as it makes progress.</summary>
/// <typeparam name="TState">The state; it must serialize through the state codec.</typeparam>
/// <param name="kind">The persisted discriminator of the job type.</param>
/// <param name="describe">Describes a state for clients; <see langword="null" /> reports nothing.</param>
public sealed class Job<TState>(string kind, Func<TState, JobProgress>? describe = null) : Job(kind)
	where TState : struct
{
	/// <summary>The last saved state. Set only by the job that owns this model.</summary>
	public TState State { get; internal set; }

	/// <inheritdoc />
	public override JobProgress Progress => Describe(State);

	/// <summary>Describes a state for clients.</summary>
	/// <param name="state">The state to describe.</param>
	public JobProgress Describe(TState state)
	{
		return describe?.Invoke(state) ?? JobProgress.None;
	}
}