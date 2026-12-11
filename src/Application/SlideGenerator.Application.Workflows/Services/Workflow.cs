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

using Microsoft.Extensions.Logging;
using SlideGenerator.Application.Workflows.Messages;
using SlideGenerator.Application.Workflows.Models;
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Application.Workflows.Services;

/// <summary>
///     A graph of <see cref="Job" />s that runs, pauses, resumes and stops as one unit. A concrete workflow adds
///     its jobs in its constructor from its input, so the same input always gives the same jobs and the same
///     indexes. The runtime attaches the dependencies and starts it.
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
	private WorkflowContext? _context;
	private CancellationTokenSource? _cts;
	private ILoggerFactory? _factory;
	private ILogger? _logger;
	private StopReason _reason;
	private Task _run = Task.CompletedTask;

	/// <summary>The workflow id.</summary>
	public WorkflowId Id { get; } = id;

	/// <summary>The display name.</summary>
	public string Name { get; } = name;

	/// <summary>The persisted discriminator that picks the factory restoring this workflow, for example <c>generation</c>.</summary>
	public abstract string Kind { get; }

	/// <summary>The workflow's status. Only the workflow writes it.</summary>
	public WorkflowStatus Status { get; private set; }

	/// <summary>When the workflow was created.</summary>
	public DateTimeOffset Created { get; private set; }

	/// <summary>When the workflow reached a terminal status, if it has.</summary>
	public DateTimeOffset? Finished { get; private set; }

	/// <summary>The jobs, by index.</summary>
	public IReadOnlyList<Job> Jobs => _jobs;

	/// <summary>Gets whether the workflow ended for good: complete, failed or cancelled.</summary>
	public bool IsFinished => Status is WorkflowStatus.Complete or WorkflowStatus.Failed or WorkflowStatus.Cancelled;

	internal WorkflowContext Context =>
		_context ?? throw new InvalidOperationException("The workflow is not attached to a runtime.");

	/// <summary>The workflow's logger; the workflow id and the running job's index are in its scope.</summary>
	protected ILogger Logger => _logger ??= (_factory = Context.Logs(Id)).CreateLogger(Kind);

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

	/// <summary>Adds a child workflow as one job; its own jobs run inside this workflow's run.</summary>
	/// <param name="child">The child workflow.</param>
	/// <param name="after">Jobs of this workflow that must complete before it starts.</param>
	/// <param name="when">A condition checked when its dependencies are done; when false it is skipped.</param>
	/// <returns>The job that wraps the child.</returns>
	protected SubWorkflowJob AddChild(Workflow child, Job[]? after = null, Func<bool>? when = null)
	{
		return Add(new SubWorkflowJob(child), after, when);
	}

	/// <summary>Serializes the input the workflow was built from.</summary>
	/// <param name="codec">The state codec.</param>
	protected abstract string SerializeInput(IStateCodec codec);

	#endregion

	#region Hooks

	/// <summary>Called at the start of every run, including after a resume; open per-run resources here.</summary>
	/// <param name="ct">Cancelled with the run.</param>
	protected virtual ValueTask OnRunStartingAsync(CancellationToken ct)
	{
		return default;
	}

	/// <summary>Called when a run ends, on pause and on a terminal status; release per-run resources here.</summary>
	protected virtual ValueTask OnRunEndedAsync()
	{
		return default;
	}

	/// <summary>Called once when the workflow reaches a terminal status; delete caches here.</summary>
	protected virtual ValueTask OnFinishedAsync()
	{
		return default;
	}

	#endregion

	#region Control

	/// <summary>Pauses a running workflow; returns once the run has unwound.</summary>
	public async Task<ControlResult> PauseAsync()
	{
		CancellationTokenSource? cts;
		Task run;
		lock (_lock)
		{
			if (Status != WorkflowStatus.Running || _reason != StopReason.None)
				return ControlResult.NotAllowed;

			_reason = StopReason.Pause;
			cts = _cts;
			run = _run;
		}

		cts?.Cancel();
		await run.ConfigureAwait(false);
		return ControlResult.Done;
	}

	/// <summary>Resumes a paused workflow; unfinished jobs continue from their saved state.</summary>
	public Task<ControlResult> ResumeAsync()
	{
		return Task.FromResult(TryBegin(WorkflowStatus.Paused) ? ControlResult.Done : ControlResult.NotAllowed);
	}

	/// <summary>Stops a workflow that has not finished; returns once its jobs are cancelled and discarded.</summary>
	public async Task<ControlResult> StopAsync()
	{
		CancellationTokenSource? cts;
		Task run;
		bool idle;
		lock (_lock)
		{
			if (Status is WorkflowStatus.Complete or WorkflowStatus.Failed or WorkflowStatus.Cancelled
				|| _reason == StopReason.Stop)
				return ControlResult.NotAllowed;

			_reason = StopReason.Stop;
			idle = Status != WorkflowStatus.Running;
			cts = _cts;
			run = _run;
		}

		if (idle)
		{
			await FinishStopAsync().ConfigureAwait(false);
		}
		else
		{
			cts?.Cancel();
			await run.ConfigureAwait(false);
		}

		return Status == WorkflowStatus.Cancelled ? ControlResult.Done : ControlResult.NotAllowed;
	}

	/// <summary>A task that completes when the current run, if any, has unwound.</summary>
	public Task WaitIdleAsync()
	{
		lock (_lock)
		{
			return _run;
		}
	}

	/// <summary>Takes a snapshot of the workflow and its jobs.</summary>
	public WorkflowView ToView()
	{
		return new WorkflowView(Id, Kind, Name, Status, Created, Finished, [.. _jobs.Select(job => job.ToView())]);
	}

	#endregion

	#region Runtime support

	internal void Attach(WorkflowContext context)
	{
		_context = context;
		if (Created == default)
			Created = context.Clock.GetUtcNow();
	}

	/// <summary>Attaches this workflow as a job of <paramref name="parent" />: it shares the parent's logger.</summary>
	internal void Adopt(Workflow parent, IWorkflowStore store, IEventPublisher events)
	{
		Attach(parent.Context with { Store = store, Events = events });
		_logger = parent.Logger;
	}

	/// <summary>Copies the parent's pause or stop reason, so the child's jobs end the way the parent's do.</summary>
	internal void Inherit(Workflow parent)
	{
		lock (_lock)
		{
			_reason = parent._reason;
		}
	}

	internal async Task AddToStoreAsync()
	{
		await Context.Store.AddAsync(ToRecord(), [.. _jobs.Select(job => job.ToRecord(Context))]).ConfigureAwait(false);
		Context.Events.Publish(new WorkflowAdded(ToView()));
	}

	internal bool Begin()
	{
		return TryBegin(WorkflowStatus.Pending);
	}

	/// <summary>Applies the stored statuses and states; anything that was running becomes paused.</summary>
	internal async Task RestoreAsync(WorkflowRecord record, IReadOnlyList<JobRecord> jobs)
	{
		lock (_lock)
		{
			Created = record.Created;
			Finished = record.Finished;
			Status = record.Status;
		}

		foreach (var stored in jobs.Where(stored => stored.Index >= 0 && stored.Index < _jobs.Count))
		{
			var job = _jobs[stored.Index];
			job.ReadState(Context.Codec, stored.State);
			job.Status = stored.Status;
		}

		if (record.Status is not (WorkflowStatus.Pending or WorkflowStatus.Running or WorkflowStatus.Paused))
			return;

		foreach (var job in _jobs.Where(job => job.Status == JobStatus.Running))
			await SetJobStatusAsync(job, JobStatus.Paused).ConfigureAwait(false);

		if (record.Status != WorkflowStatus.Paused)
			await SetStatusAsync(WorkflowStatus.Paused).ConfigureAwait(false);
	}

	/// <summary>Runs the hooks and the graph of a run; used directly by a parent for a child workflow.</summary>
	internal async Task<WorkflowStatus> ExecuteAsync(CancellationToken ct)
	{
		try
		{
			await OnRunStartingAsync(ct).ConfigureAwait(false);
			await LoopAsync(ct).ConfigureAwait(false);
			ct.ThrowIfCancellationRequested();
			return _jobs.Any(job => job.Status == JobStatus.Failed) ? WorkflowStatus.Failed : WorkflowStatus.Complete;
		}
		finally
		{
			try
			{
				await OnRunEndedAsync().ConfigureAwait(false);
			}
			catch (Exception ex)
			{
				Logger.LogError(ex, "Workflow {Name} failed to end its run cleanly.", Name);
			}
		}
	}

	/// <summary>Cancels every job that has not finished, discarding the partial work of those that started.</summary>
	internal async ValueTask CancelJobsAsync()
	{
		foreach (var job in _jobs.Where(job => job.Status is JobStatus.Pending or JobStatus.Running or JobStatus.Paused))
		{
			if (job.Status != JobStatus.Pending)
				await DiscardAsync(job).ConfigureAwait(false);

			await SetJobStatusAsync(job, JobStatus.Cancelled).ConfigureAwait(false);
		}
	}

	#endregion

	#region Run

	private bool TryBegin(WorkflowStatus from)
	{
		CancellationToken ct;
		var idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		lock (_lock)
		{
			if (Status != from)
				return false;

			_reason = StopReason.None;
			_cts?.Dispose();
			_cts = new CancellationTokenSource();
			ct = _cts.Token;
			_run = idle.Task;
			Status = WorkflowStatus.Running;
		}

		_ = Task.Run(async () =>
		{
			try
			{
				await WriteStatusAsync().ConfigureAwait(false);
				await RunAsync(ct).ConfigureAwait(false);
			}
			finally
			{
				idle.SetResult();
			}
		}, CancellationToken.None);
		return true;
	}

	private async Task RunAsync(CancellationToken ct)
	{
		using var scope = Logger.BeginScope(new Dictionary<string, object> { [WorkflowLog.WorkflowId] = Id.ToString() });

		WorkflowStatus? outcome;
		try
		{
			outcome = await ExecuteAsync(ct).ConfigureAwait(false);
		}
		catch (OperationCanceledException) when (ct.IsCancellationRequested)
		{
			outcome = null;
		}
		catch (Exception ex)
		{
			Logger.LogError(ex, "Workflow {Name} failed outside its jobs.", Name);
			foreach (var job in _jobs.Where(job => job.Status == JobStatus.Pending))
				await SetJobStatusAsync(job, JobStatus.Skipped).ConfigureAwait(false);

			outcome = WorkflowStatus.Failed;
		}

		StopReason reason;
		lock (_lock)
		{
			reason = _reason;
		}

		if (outcome is null && reason == StopReason.Stop)
		{
			await FinishStopAsync().ConfigureAwait(false);
		}
		else if (outcome is null)
		{
			CloseLogs();
			await SetStatusAsync(WorkflowStatus.Paused).ConfigureAwait(false);
		}
		else
		{
			await SetStatusAsync(outcome.Value).ConfigureAwait(false);
			await FinishAsync().ConfigureAwait(false);
			CloseLogs();
		}
	}

	private async Task LoopAsync(CancellationToken ct)
	{
		var started = new HashSet<Job>();
		var running = new HashSet<Task>();
		while (true)
		{
			if (!ct.IsCancellationRequested)
				foreach (var job in _jobs)
					if (await TryScheduleAsync(job, started, ct).ConfigureAwait(false) is { } task)
						running.Add(task);

			if (running.Count == 0)
				return;

			running.Remove(await Task.WhenAny(running).ConfigureAwait(false));
		}
	}

	private async Task<Task?> TryScheduleAsync(Job job, HashSet<Job> started, CancellationToken ct)
	{
		if (job.Status is not (JobStatus.Pending or JobStatus.Paused) || started.Contains(job))
			return null;

		if (job.Dependencies.Any(dependency =>
				dependency.Status is JobStatus.Failed or JobStatus.Skipped or JobStatus.Cancelled))
		{
			await SetJobStatusAsync(job, JobStatus.Skipped).ConfigureAwait(false);
			return null;
		}

		if (job.Dependencies.Any(dependency => dependency.Status != JobStatus.Complete))
			return null;

		try
		{
			if (job.Condition is { } condition && !condition())
			{
				await SetJobStatusAsync(job, JobStatus.Skipped).ConfigureAwait(false);
				return null;
			}
		}
		catch (Exception ex)
		{
			Logger.LogError(ex, "The condition of job {Job} threw.", job.Index);
			await SetJobStatusAsync(job, JobStatus.Failed).ConfigureAwait(false);
			return null;
		}

		started.Add(job);
		return RunJobAsync(job, ct);
	}

	private async Task RunJobAsync(Job job, CancellationToken ct)
	{
		var recovery = job.Status == JobStatus.Paused;
		IDisposable? lease = null;
		try
		{
			if (job.UsesGate)
				lease = await Context.Gate.AcquireAsync(ct).ConfigureAwait(false);

			await SetJobStatusAsync(job, JobStatus.Running).ConfigureAwait(false);
			using (Logger.BeginScope(new Dictionary<string, object> { [WorkflowLog.JobIndex] = job.Index }))
			{
				await job.RunAsync(new JobRun(Logger, recovery, new RowReporter(Id, job.Index, Context.Events)), ct).ConfigureAwait(false);
			}

			await SetJobStatusAsync(job, JobStatus.Complete).ConfigureAwait(false);
		}
		catch (OperationCanceledException) when (ct.IsCancellationRequested)
		{
			await InterruptAsync(job).ConfigureAwait(false);
		}
		catch (Exception ex)
		{
			Logger.LogError(ex, "Job {Job} of workflow {Name} failed.", job.Index, Name);
			await SetJobStatusAsync(job, JobStatus.Failed).ConfigureAwait(false);
		}
		finally
		{
			lease?.Dispose();
		}
	}

	/// <summary>A job's run was cancelled: a stop cancels and discards it, a pause leaves it to continue later.</summary>
	private async Task InterruptAsync(Job job)
	{
		StopReason reason;
		lock (_lock)
		{
			reason = _reason;
		}

		if (reason == StopReason.Stop)
		{
			if (job.Status != JobStatus.Pending)
				await DiscardAsync(job).ConfigureAwait(false);

			await SetJobStatusAsync(job, JobStatus.Cancelled).ConfigureAwait(false);
		}
		else if (job.Status == JobStatus.Running)
		{
			await SetJobStatusAsync(job, JobStatus.Paused).ConfigureAwait(false);
		}
	}

	private async Task FinishStopAsync()
	{
		await CancelJobsAsync().ConfigureAwait(false);
		await SetStatusAsync(WorkflowStatus.Cancelled).ConfigureAwait(false);
		await FinishAsync().ConfigureAwait(false);
		CloseLogs();
	}

	private async Task FinishAsync()
	{
		try
		{
			await OnFinishedAsync().ConfigureAwait(false);
		}
		catch (Exception ex)
		{
			Logger.LogError(ex, "Workflow {Name} failed to clean up after finishing.", Name);
		}
	}

	private async Task DiscardAsync(Job job)
	{
		try
		{
			await job.DiscardAsync(Logger).ConfigureAwait(false);
		}
		catch (Exception ex)
		{
			Logger.LogError(ex, "Job {Job} of workflow {Name} failed to discard its partial work.", job.Index, Name);
		}
	}

	private void CloseLogs()
	{
		_logger = null;
		_factory?.Dispose();
		_factory = null;
	}

	#endregion

	#region Status

	private async Task SetJobStatusAsync(Job job, JobStatus status)
	{
		job.Status = status;
		try
		{
			await Context.Store.SaveNowAsync(job.ToRecord(Context)).ConfigureAwait(false);
		}
		catch (Exception ex)
		{
			// The in-memory status stays authoritative: a failing store must not leave the job task faulted
			// and the workflow believing the job is still running.
			Logger.LogError(ex, "Job {Job} of workflow {Name} could not persist status {Status}.", job.Index, Name,
				status);
		}

		Context.Events.Publish(new JobStatusChanged(Id, job.Index, status));
	}

	private Task SetStatusAsync(WorkflowStatus status)
	{
		lock (_lock)
		{
			Status = status;
		}

		return WriteStatusAsync();
	}

	private async Task WriteStatusAsync()
	{
		WorkflowStatus status;
		DateTimeOffset? finished;
		lock (_lock)
		{
			status = Status;
			if (status is WorkflowStatus.Complete or WorkflowStatus.Failed or WorkflowStatus.Cancelled)
				Finished ??= Context.Clock.GetUtcNow();

			finished = Finished;
		}

		try
		{
			await Context.Store.SetStatusAsync(Id, status, finished).ConfigureAwait(false);
		}
		catch (Exception ex)
		{
			Logger.LogError(ex, "Workflow {Name} could not persist status {Status}.", Name, status);
		}

		Context.Events.Publish(new WorkflowStatusChanged(Id, status));
	}

	private WorkflowRecord ToRecord()
	{
		return new WorkflowRecord(Id, Kind, Name, SerializeInput(Context.Codec), Status, Created, Finished);
	}

	private enum StopReason : byte
	{
		None,
		Pause,
		Stop
	}

	#endregion
}
