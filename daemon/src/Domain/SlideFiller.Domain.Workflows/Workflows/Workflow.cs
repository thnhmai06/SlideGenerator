/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Workflows
 * File: Workflow.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Jobs;

namespace SlideFiller.Domain.Workflows.Workflows;

/// <summary>A run: jobs that do not depend on each other, in the order of their priority.</summary>
public sealed class Workflow(WorkflowId id, string name, string kind, object input)
{
	private readonly List<Job> _jobs = [];

	/// <summary>Identifier.</summary>
	public WorkflowId Id { get; } = id;

	/// <summary>Name.</summary>
	public string Name { get; } = name;

	/// <summary>What kind of run it is.</summary>
	public string Kind { get; } = kind;

	/// <summary>What the jobs are made from.</summary>
	public object Input { get; } = input;

	/// <summary>Where it stands, from its jobs.</summary>
	public Status Status => _jobs.Select(job => job.Status).Combine();

	/// <summary>Position among the runs; <see langword="null" /> while it is not in the queue.</summary>
	public long? Order { get; internal set; }

	/// <summary>1, plus one for every time it goes on after nothing of it was waiting or running.</summary>
	public int Attempt { get; internal set; } = 1;

	/// <summary>When it was started.</summary>
	public DateTimeOffset Created { get; internal set; }

	/// <summary>When it ended; <see langword="null" /> while it has not.</summary>
	public DateTimeOffset? Finished { get; internal set; }

	/// <summary>Sum of the warnings of its jobs.</summary>
	public int Warnings => _jobs.Sum(job => job.Warnings);

	/// <summary>The jobs, in queue order.</summary>
	public IReadOnlyList<Job> Jobs => _jobs;

	/// <summary>Adds a job as the last one.</summary>
	public TJob Add<TJob>(TJob job) where TJob : Job
	{
		job.Order = _jobs.Count == 0 ? 1 : _jobs[^1].Order + 1;
		_jobs.Add(job);
		return job;
	}

	internal void Remove(Job job)
	{
		_jobs.Remove(job);
	}

	// Stored jobs come back with their own positions.
	internal void Sort()
	{
		_jobs.Sort((left, right) => left.Order.CompareTo(right.Order));
	}

	internal Outcome Move(IReadOnlyList<JobId> moved, JobId? before)
	{
		var outcome = Queue.Move(_jobs, job => job.Id, moved, before, job => job.Status.IsQueued);
		if (outcome == Outcome.Accepted)
			for (var i = 0; i < _jobs.Count; i++)
				_jobs[i].Order = i + 1;

		return outcome;
	}
}
