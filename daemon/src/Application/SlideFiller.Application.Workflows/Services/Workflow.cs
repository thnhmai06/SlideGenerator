/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Workflows
 * File: Workflow.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SlideFiller.Application.Workflows.Models;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Domain.Workflows.Workflows;
using DomainWorkflow = SlideFiller.Domain.Workflows.Workflows.Workflow;

namespace SlideFiller.Application.Workflows.Services;

/// <summary>
///     A workflow while the system runs: the live object around the Domain <see cref="DomainWorkflow" /> that holds
///     its jobs' runtime (hooks, locks). A concrete workflow adds its jobs in its
///     constructor from its input, so the same input always gives the same jobs and the same indexes; the
///     <see cref="WorkflowRunner" /> executes it.
/// </summary>
/// <remarks>
///     Pausing interrupts the jobs at work; resuming runs the unfinished ones again, each from its last saved state.
/// </remarks>
public abstract class Workflow
{
	private readonly List<Job> _jobs = [];
	private readonly Lock _lock = new();

	/// <summary>Creates the live workflow around a new Domain model.</summary>
	/// <param name="id">The workflow id.</param>
	/// <param name="name">The display name.</param>
	/// <param name="kind">The persisted discriminator that picks the factory restoring this workflow.</param>
	/// <param name="input">The input the workflow was built from; the runner persists it.</param>
	protected Workflow(WorkflowId id, string name, string kind, object input)
	{
		Model = new DomainWorkflow(id, name, kind, input);
	}

	/// <summary>The business state of the workflow.</summary>
	public DomainWorkflow Model { get; }

	/// <summary>The runner that executes the workflow once it lives in the runtime.</summary>
	internal WorkflowRunner? Runner { get; set; }

	/// <summary>
	///     The workflow's log, for the hooks: it is the log of the run in progress, and discards what is written
	///     before the workflow lives in the runtime.
	/// </summary>
	protected ILogger Log => Runner?.Logger ?? NullLogger.Instance;

	/// <summary>The workflow id.</summary>
	public WorkflowId Id => Model.Id;

	/// <summary>The display name.</summary>
	public string Name => Model.Name;

	/// <summary>The persisted discriminator of the workflow type.</summary>
	public string Kind => Model.Kind;

	/// <summary>The input the workflow was built from.</summary>
	public object Input => Model.Input;

	/// <summary>The workflow's status.</summary>
	public WorkflowStatus Status
	{
		get
		{
			lock (_lock)
			{
				return Model.Status;
			}
		}
	}

	/// <summary>When the workflow was created.</summary>
	public DateTimeOffset Created => Model.Created;

	/// <summary>When the workflow reached a terminal status, if it has.</summary>
	public DateTimeOffset? Finished => Model.Finished;

	/// <summary>Gets whether the workflow ended for good: complete or cancelled.</summary>
	public bool IsFinished => Model.IsFinished;

	/// <summary>The status the workflow has when none of its jobs is at work.</summary>
	public WorkflowStatus Outcome => Model.Outcome;

	/// <summary>The jobs, by index.</summary>
	public IReadOnlyList<Job> Jobs => _jobs;

	/// <summary>Adds a job. The job gets the next index.</summary>
	/// <param name="job">The job to add.</param>
	/// <param name="after">Jobs of this workflow that must complete before it starts.</param>
	/// <param name="when">A condition checked when its dependencies are done; when false the job is skipped.</param>
	/// <returns>The job.</returns>
	protected TJob Add<TJob>(TJob job, Job[]? after = null, Func<bool>? when = null) where TJob : Job
	{
		Model.Add(job.Model, after?.Select(dependency => dependency.Model).ToArray(), when);
		job.Workflow = this;
		_jobs.Add(job);
		return job;
	}

	/// <summary>Takes a snapshot of the workflow and its jobs.</summary>
	public WorkflowView ToView()
	{
		return new WorkflowView(Id, Kind, Name, Status, Created, Finished, [.. _jobs.Select(job => job.ToView())]);
	}

	#region Hooks

	/// <summary>Called at the start of every run, including after a resume; open per-run resources here.</summary>
	/// <param name="ct">Cancelled with the run.</param>
	public virtual ValueTask OnRunStartingAsync(CancellationToken ct)
	{
		return default;
	}

	/// <summary>Called when a run ends, on pause and on a terminal status; release per-run resources here.</summary>
	public virtual ValueTask OnRunEndedAsync()
	{
		return default;
	}

	/// <summary>Called once when the workflow reaches a terminal status; delete caches here.</summary>
	public virtual ValueTask OnFinishedAsync()
	{
		return default;
	}

	#endregion

	#region Transitions

	/// <summary>Sets the workflow's status; a terminal one also stamps <see cref="Finished" />.</summary>
	/// <param name="status">The new status.</param>
	/// <param name="now">The current time.</param>
	public void SetStatus(WorkflowStatus status, DateTimeOffset now)
	{
		lock (_lock)
		{
			Model.SetStatus(status, now);
		}
	}

	/// <summary>Sets the status of one of the workflow's jobs.</summary>
	/// <param name="job">A job of this workflow.</param>
	/// <param name="status">The new status.</param>
	public void SetJobStatus(Job job, JobStatus status)
	{
		lock (_lock)
		{
			Model.SetJobStatus(job.Model, status);
		}
	}

	/// <summary>Reads a job's status under the workflow's lock.</summary>
	/// <param name="job">A job of this workflow.</param>
	internal JobStatus StatusOf(Job job)
	{
		lock (_lock)
		{
			return job.Model.Status;
		}
	}

	/// <summary>Stamps the creation time of a new workflow; a restored one keeps its own.</summary>
	/// <param name="now">The current time.</param>
	public void MarkCreated(DateTimeOffset now)
	{
		lock (_lock)
		{
			Model.MarkCreated(now);
		}
	}

	/// <summary>Puts back what was stored about a workflow.</summary>
	public void Restore(WorkflowStatus status, DateTimeOffset created, DateTimeOffset? finished)
	{
		lock (_lock)
		{
			Model.Restore(status, created, finished);
		}
	}

	/// <summary>Tells whether a job can never start, because a job it depends on was cancelled or skipped.</summary>
	/// <param name="job">A job of this workflow.</param>
	internal bool IsOrphan(Job job)
	{
		lock (_lock)
		{
			return job.Model.IsOrphan;
		}
	}

	/// <summary>Tells whether a job may start now, must be skipped, or has to wait for its dependencies.</summary>
	/// <param name="job">A job of this workflow.</param>
	/// <exception cref="Exception">The job's condition threw.</exception>
	public JobReadiness Evaluate(Job job)
	{
		lock (_lock)
		{
			return Model.Evaluate(job.Model);
		}
	}

	#endregion
}
