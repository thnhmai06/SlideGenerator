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
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Domain.Workflows.Workflows;
using SlideFiller.Shared;
using DomainJob = SlideFiller.Domain.Workflows.Jobs.Job;
using DomainWorkflow = SlideFiller.Domain.Workflows.Workflows.Workflow;

namespace SlideFiller.Application.Workflows.Services;

/// <summary>
///     The live form of a domain run. A derived run adds its jobs in its constructor from its stored input, so the same
///     input gives the same jobs.
/// </summary>
public abstract class Workflow
{
	private readonly Dictionary<DomainJob, Job> _byModel = [];

	// Replaced as a whole, so it can be read while the runtime removes or moves jobs.
	private volatile Job[] _jobs = [];

	/// <summary>Creates the run.</summary>
	protected Workflow(WorkflowId id, string name, string kind, object input)
	{
		Model = new DomainWorkflow(id, name, kind, input);
	}

	/// <summary>The domain run.</summary>
	public DomainWorkflow Model { get; }

	/// <summary>Identifier.</summary>
	public WorkflowId Id => Model.Id;

	/// <summary>Name.</summary>
	public string Name => Model.Name;

	/// <summary>What kind of run it is.</summary>
	public string Kind => Model.Kind;

	/// <summary>What the jobs are made from.</summary>
	public object Input => Model.Input;

	/// <summary>Where it stands.</summary>
	public Status Status => _jobs.Select(job => job.Status).Combine();

	/// <summary>Position among the runs; <see langword="null" /> while it is not in the queue.</summary>
	public long? Order => Model.Order;

	/// <summary>1, plus one for every time it goes on again.</summary>
	public int Attempt => Model.Attempt;

	/// <summary>When it was started.</summary>
	public DateTimeOffset Created => Model.Created;

	/// <summary>When it ended.</summary>
	public DateTimeOffset? Finished => Model.Finished;

	/// <summary>The jobs, in queue order.</summary>
	public IReadOnlyList<Job> Jobs => _jobs;

	/// <summary>The log of the run.</summary>
	protected ILog Log => RunLog;

	internal ILog RunLog { get; set; } = null!;

	internal Runtime? Runtime { get; set; }

	/// <summary>Adds a job as the last one.</summary>
	protected TJob Add<TJob>(TJob job) where TJob : Job
	{
		Model.Add(job.Model);
		job.Workflow = this;
		job.Reset();
		_byModel.Add(job.Model, job);
		Refresh();
		return job;
	}

	internal Job Of(DomainJob model)
	{
		return _byModel[model];
	}

	internal void Remove(Job job)
	{
		Model.Remove(job.Model);
		_byModel.Remove(job.Model);
		Refresh();
	}

	internal Outcome Move(IReadOnlyList<JobId> moved, JobId? before)
	{
		var outcome = Model.Move(moved, before);
		Refresh();
		return outcome;
	}

	internal void Sort()
	{
		Model.Sort();
		Refresh();
	}

	private void Refresh()
	{
		_jobs = [.. Model.Jobs.Select(Of)];
	}

	/// <summary>
	///     Called after the last execution of the run ended; <paramref name="over" /> when it is complete, cancelled or
	///     deleted. A later execution of the run waits for it.
	/// </summary>
	public virtual ValueTask OnIdleAsync(bool over)
	{
		return default;
	}

	/// <summary>Gets the log of the run at one of its jobs.</summary>
	public virtual ILog LogOf(Job job)
	{
		return Log.At("job", job.Id, job.Attempt);
	}

	/// <summary>Writes why a job failed.</summary>
	public virtual void LogFailure(Job job, Problem problem, Exception? error)
	{
		LogOf(job).Write(LogLevel.Error, problem, error);
	}
}
