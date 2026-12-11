/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: Workflow.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Workflows.Models;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;
using DomainWorkflow = SlideGenerator.Domain.Workflows.Workflows.Workflow;

namespace SlideGenerator.Application.Workflows.Services;

/// <summary>
///     A workflow while the system runs: the live object around the Domain <see cref="DomainWorkflow" /> that holds
///     its jobs' runtime (hooks, locks, the pause or stop reason). A concrete workflow adds its jobs in its
///     constructor from its input, so the same input always gives the same jobs and the same indexes; the
///     <see cref="WorkflowRunner" /> executes it.
/// </summary>
/// <remarks>
///     A pause cancels the run, so every running job is interrupted and the run unwinds; resuming runs the graph again
///     and each unfinished job continues from its last saved state.
/// </remarks>
public abstract class Workflow
{
	private readonly List<Job> _jobs = [];
	private readonly Lock _lock = new();
	private StopReason _reason;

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

	/// <summary>Gets whether the workflow ended for good: complete, failed or cancelled.</summary>
	public bool IsFinished => Model.IsFinished;

	/// <summary>The status a run that was not interrupted ends with: failed when any job failed.</summary>
	public WorkflowStatus Outcome => Model.Outcome;

	/// <summary>The jobs, by index.</summary>
	public IReadOnlyList<Job> Jobs => _jobs;

	/// <summary>Why the current run is being interrupted, if it is.</summary>
	public StopReason Reason
	{
		get
		{
			lock (_lock)
			{
				return _reason;
			}
		}
	}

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

	/// <summary>Starts a run when the workflow is in the given status: it becomes running and the reason is cleared.</summary>
	/// <param name="from">The status the workflow must be in (pending to start, paused to resume).</param>
	/// <returns><see langword="false" /> when the workflow is in another status or is being stopped.</returns>
	public bool TryBegin(WorkflowStatus from)
	{
		lock (_lock)
		{
			if (_reason == StopReason.Stop || Model.Status != from)
				return false;

			_reason = StopReason.None;
			Model.SetStatus(WorkflowStatus.Running, default);
			return true;
		}
	}

	/// <summary>Asks the current run to pause or stop.</summary>
	/// <param name="reason">Pause or stop.</param>
	/// <param name="idle">Whether no run is going on, so a stop has nothing to unwind.</param>
	/// <returns><see langword="false" /> when the request is not allowed in the current status.</returns>
	public bool TryRequest(StopReason reason, out bool idle)
	{
		lock (_lock)
		{
			idle = Model.Status != WorkflowStatus.Running;
			var allowed = reason switch
			{
				StopReason.Pause => Model.CanPause && _reason == StopReason.None,
				StopReason.Stop => Model.CanStop && _reason != StopReason.Stop,
				_ => false
			};
			if (allowed)
				_reason = reason;

			return allowed;
		}
	}

	/// <summary>Copies the parent's pause or stop reason, so the child's jobs end the way the parent's do.</summary>
	/// <param name="parent">The parent workflow.</param>
	public void InheritReason(Workflow parent)
	{
		var reason = parent.Reason;
		lock (_lock)
		{
			_reason = reason;
		}
	}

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

	/// <summary>Takes a snapshot of the workflow and its jobs.</summary>
	public WorkflowView ToView()
	{
		return new WorkflowView(Id, Kind, Name, Status, Created, Finished, [.. _jobs.Select(job => job.ToView())]);
	}
}

/// <summary>Why a run is being interrupted.</summary>
public enum StopReason : byte
{
	/// <summary>The run is not being interrupted.</summary>
	None,

	/// <summary>The run is cancelled and its jobs continue later from their state.</summary>
	Pause,

	/// <summary>The run is cancelled and the partial work is discarded.</summary>
	Stop
}
