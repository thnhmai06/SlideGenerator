/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Workflows
 * File: Workflow.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Domain.Workflows.Jobs;

namespace SlideGenerator.Domain.Workflows.Workflows;

/// <summary>
///     The business model of a workflow: a graph of <see cref="Job" />s with a status. It holds the definition, the
///     statuses and the rules derived from them; it knows nothing of how or when it runs.
/// </summary>
/// <remarks>
///     Only the workflow writes statuses (its own and its jobs'); only a job writes its state.
/// </remarks>
/// <param name="id">The workflow id.</param>
/// <param name="name">The display name.</param>
/// <param name="kind">
///     The persisted discriminator that picks the factory restoring this workflow, for example
///     <c>generation</c>.
/// </param>
/// <param name="input">The input the workflow was built from.</param>
public sealed class Workflow(WorkflowId id, string name, string kind, object input)
{
	private readonly List<Job> _jobs = [];

	/// <summary>The workflow id.</summary>
	public WorkflowId Id { get; } = id;

	/// <summary>The display name.</summary>
	public string Name { get; } = name;

	/// <summary>The persisted discriminator that picks the factory restoring this workflow.</summary>
	public string Kind { get; } = kind;

	/// <summary>The input the workflow was built from.</summary>
	public object Input { get; } = input;

	/// <summary>The workflow's status.</summary>
	public WorkflowStatus Status { get; private set; }

	/// <summary>When the workflow was created.</summary>
	public DateTimeOffset Created { get; private set; }

	/// <summary>When the workflow reached a terminal status, if it has.</summary>
	public DateTimeOffset? Finished { get; private set; }

	/// <summary>The jobs, by index.</summary>
	public IReadOnlyList<Job> Jobs => _jobs;

	/// <summary>Gets whether the workflow ended for good: complete or cancelled. A failed one can be resumed.</summary>
	public bool IsFinished => Status is WorkflowStatus.Complete or WorkflowStatus.Cancelled;

	/// <summary>
	///     The status the workflow has when none of its jobs is at work: failed when any job failed, paused while any is
	///     unfinished, cancelled when every job that could run was cancelled, otherwise complete.
	/// </summary>
	public WorkflowStatus Outcome =>
		Has(JobStatus.Failed) ? WorkflowStatus.Failed :
		Has(JobStatus.Pending) || Has(JobStatus.Running) || Has(JobStatus.Paused) ? WorkflowStatus.Paused :
		Has(JobStatus.Cancelled) && !Has(JobStatus.Complete) ? WorkflowStatus.Cancelled : WorkflowStatus.Complete;

	/// <summary>How many of the jobs are complete.</summary>
	public WorkflowProgress Progress =>
		new(_jobs.Count(job => job.Status == JobStatus.Complete), _jobs.Count);

	#region Building

	/// <summary>Adds a job. The job gets the next index.</summary>
	/// <param name="job">The job to add.</param>
	/// <param name="after">Jobs of this workflow that must complete before it starts.</param>
	/// <param name="when">A condition checked when its dependencies are done; when false the job is skipped.</param>
	/// <returns>The job.</returns>
	public TJob Add<TJob>(TJob job, IReadOnlyList<Job>? after = null, Func<bool>? when = null) where TJob : Job
	{
		if (job.Index >= 0)
			throw new InvalidOperationException("The job already belongs to a workflow.");

		if (after is not null && after.Any(dependency => dependency.Workflow != this))
			throw new ArgumentException("A dependency belongs to another workflow.", nameof(after));

		job.Index = _jobs.Count;
		job.Workflow = this;
		job.Dependencies = after ?? [];
		job.Condition = when;
		_jobs.Add(job);
		return job;
	}

	#endregion

	#region Rules

	/// <summary>Tells whether a job may start now, must be skipped, or has to wait for its dependencies.</summary>
	/// <param name="job">A job of this workflow.</param>
	/// <exception cref="Exception">The job's condition threw.</exception>
	public JobReadiness Evaluate(Job job)
	{
		if (job.Status is not (JobStatus.Pending or JobStatus.Paused or JobStatus.Failed))
			return JobReadiness.Wait;

		if (job.IsOrphan)
			return JobReadiness.Skip;

		if (job.Dependencies.Any(dependency => dependency.Status != JobStatus.Complete))
			return JobReadiness.Wait;

		return job.Condition is { } condition && !condition() ? JobReadiness.Skip : JobReadiness.Ready;
	}

	private bool Has(JobStatus status)
	{
		return _jobs.Any(job => job.Status == status);
	}

	#endregion

	#region State

	/// <summary>Sets the workflow's status; a terminal one also stamps <see cref="Finished" />.</summary>
	/// <param name="status">The new status.</param>
	/// <param name="now">The current time.</param>
	public void SetStatus(WorkflowStatus status, DateTimeOffset now)
	{
		Status = status;
		if (IsFinished)
			Finished ??= now;
	}

	/// <summary>Sets the status of one of the workflow's jobs.</summary>
	/// <param name="job">A job of this workflow.</param>
	/// <param name="status">The new status.</param>
	public void SetJobStatus(Job job, JobStatus status)
	{
		if (job.Workflow != this)
			throw new ArgumentException("The job belongs to another workflow.", nameof(job));

		job.Status = status;
	}

	/// <summary>Stamps the creation time of a new workflow; a restored one keeps its own.</summary>
	/// <param name="now">The current time.</param>
	public void MarkCreated(DateTimeOffset now)
	{
		if (Created == default)
			Created = now;
	}

	/// <summary>Puts back what was stored about a workflow.</summary>
	public void Restore(WorkflowStatus status, DateTimeOffset created, DateTimeOffset? finished)
	{
		Created = created;
		Finished = finished;
		SetStatus(status, default);
	}

	#endregion
}

/// <summary>What a workflow says about a job that has not run yet.</summary>
public enum JobReadiness : byte
{
	/// <summary>Not now: it runs, has finished, or waits for its dependencies.</summary>
	Wait,

	/// <summary>A dependency was cancelled or skipped, or its condition is false.</summary>
	Skip,

	/// <summary>It may start.</summary>
	Ready
}