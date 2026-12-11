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
///     A graph of <see cref="Job" />s that is paused, resumed and stopped as one unit. A concrete workflow adds its
///     jobs in its constructor from its input, so the same input always gives the same jobs and the same indexes.
///     It holds the definition, the statuses and the rules of their transitions; a runner (Application) executes it.
/// </summary>
/// <remarks>
///     Only the workflow writes statuses (its own and its jobs'); only a job writes its state. A pause cancels the
///     run, so every running job is interrupted and the run unwinds; resuming runs the graph again and each
///     unfinished job continues from its last saved state.
/// </remarks>
/// <param name="id">The workflow id.</param>
/// <param name="name">The display name.</param>
public abstract class Workflow(WorkflowId id, string name)
{
	private readonly List<Job> _jobs = [];
	private readonly Lock _lock = new();
	private StopReason _reason;
	private WorkflowStatus _status;

	/// <summary>The workflow id.</summary>
	public WorkflowId Id { get; } = id;

	/// <summary>The display name.</summary>
	public string Name { get; } = name;

	/// <summary>The persisted discriminator that picks the factory restoring this workflow, for example <c>generation</c>.</summary>
	public abstract string Kind { get; }

	/// <summary>The input the workflow was built from; the runner persists it.</summary>
	public abstract object Input { get; }

	/// <summary>The workflow's status.</summary>
	public WorkflowStatus Status
	{
		get
		{
			lock (_lock)
			{
				return _status;
			}
		}
	}

	/// <summary>When the workflow was created.</summary>
	public DateTimeOffset Created { get; private set; }

	/// <summary>When the workflow reached a terminal status, if it has.</summary>
	public DateTimeOffset? Finished { get; private set; }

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

	/// <summary>The jobs, by index.</summary>
	public IReadOnlyList<Job> Jobs => _jobs;

	/// <summary>Gets whether the workflow ended for good: complete, failed or cancelled.</summary>
	public bool IsFinished => Status is WorkflowStatus.Complete or WorkflowStatus.Failed or WorkflowStatus.Cancelled;

	/// <summary>The status a run that was not interrupted ends with: failed when any job failed.</summary>
	public WorkflowStatus Outcome =>
		_jobs.Any(job => job.Status == JobStatus.Failed) ? WorkflowStatus.Failed : WorkflowStatus.Complete;

	/// <summary>Who hears about the state changes of the jobs; set by the runner.</summary>
	public IJobObserver? Observer { get; set; }

	#region Building

	/// <summary>Adds a job. The job gets the next index.</summary>
	/// <param name="job">The job to add.</param>
	/// <param name="after">Jobs of this workflow that must complete before it starts.</param>
	/// <param name="when">A condition checked when its dependencies are done; when false the job is skipped.</param>
	/// <returns>The job.</returns>
	protected TJob Add<TJob>(TJob job, Job[]? after = null, Func<bool>? when = null) where TJob : Job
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
	/// <returns><see langword="false" /> when the workflow is in another status.</returns>
	public bool TryBegin(WorkflowStatus from)
	{
		lock (_lock)
		{
			if (Status != from)
				return false;

			_reason = StopReason.None;
			SetStatusCore(WorkflowStatus.Running, default);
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
			idle = Status != WorkflowStatus.Running;
			var allowed = reason switch
			{
				StopReason.Pause => Status == WorkflowStatus.Running && Reason == StopReason.None,
				StopReason.Stop => !IsFinished && Reason != StopReason.Stop,
				_ => false
			};
			if (allowed)
				_reason = reason;

			return allowed;
		}
	}

	/// <summary>Sets the workflow's status; a terminal one also stamps <see cref="Finished" />.</summary>
	/// <param name="status">The new status.</param>
	/// <param name="now">The current time.</param>
	public void SetStatus(WorkflowStatus status, DateTimeOffset now)
	{
		lock (_lock)
		{
			SetStatusCore(status, now);
		}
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
		lock (_lock)
		{
			Created = created;
			Finished = finished;
			SetStatusCore(status, default);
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

	/// <summary>Tells whether a job may start now, must be skipped, or has to wait for its dependencies.</summary>
	/// <param name="job">A job of this workflow.</param>
	/// <exception cref="Exception">The job's condition threw.</exception>
	public JobReadiness Evaluate(Job job)
	{
		if (job.Status is not (JobStatus.Pending or JobStatus.Paused))
			return JobReadiness.Wait;

		if (job.Dependencies.Any(dependency =>
				dependency.Status is JobStatus.Failed or JobStatus.Skipped or JobStatus.Cancelled))
			return JobReadiness.Skip;

		if (job.Dependencies.Any(dependency => dependency.Status != JobStatus.Complete))
			return JobReadiness.Wait;

		return job.Condition is { } condition && !condition() ? JobReadiness.Skip : JobReadiness.Ready;
	}

	/// <summary>Takes a snapshot of the workflow and its jobs.</summary>
	public WorkflowView ToView()
	{
		return new WorkflowView(Id, Kind, Name, Status, Created, Finished, [.. _jobs.Select(job => job.ToView())]);
	}

	private void SetStatusCore(WorkflowStatus status, DateTimeOffset now)
	{
		_status = status;
		if (status is WorkflowStatus.Complete or WorkflowStatus.Failed or WorkflowStatus.Cancelled)
			Finished ??= now;
	}

	#endregion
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

/// <summary>What a workflow says about a job that has not run yet.</summary>
public enum JobReadiness : byte
{
	/// <summary>Not now: it already ran or waits for its dependencies.</summary>
	Wait,

	/// <summary>A dependency failed or was skipped, or its condition is false.</summary>
	Skip,

	/// <summary>It may start.</summary>
	Ready
}
