/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: WorkflowRunner.cs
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
using SlideGenerator.Domain.Workflows.Control;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Application.Workflows.Services;

/// <summary>
///     Runs one <see cref="Workflow" />: the run loop, the gate slots, the writes to the store, the events and the
///     log. The workflow holds the definition and the transition rules; the runner does everything that touches the
///     outside,.
/// </summary>
/// <remarks>
///     A pause cancels the run, so every running job is interrupted and the run unwinds; resuming runs the graph
///     again and each unfinished job continues from its last saved state.
/// </remarks>
public sealed class WorkflowRunner
{
	private readonly WorkflowContext _context;
	private readonly Lock _lock = new();
	private CancellationTokenSource? _cts;
	private ILoggerFactory? _factory;
	private ILogger? _logger;
	private Task _run = Task.CompletedTask;

	/// <summary>Attaches a runner to a workflow that lives in the runtime.</summary>
	/// <param name="workflow">The workflow to run.</param>
	/// <param name="context">The dependencies of the runtime.</param>
	internal WorkflowRunner(Workflow workflow, WorkflowContext context)
	{
		Workflow = workflow;
		_context = context;
		workflow.Runner = this;
		workflow.MarkCreated(context.Clock.GetUtcNow());
	}

	/// <summary>Runs a child workflow inside its parent's run: nothing is persisted or published, the log is shared.</summary>
	private WorkflowRunner(Workflow child, WorkflowRunner parent)
		: this(child, parent._context with { Store = Detached.Instance, Events = Detached.Instance })
	{
		_logger = parent.Logger;
	}

	/// <summary>The workflow this runner runs.</summary>
	public Workflow Workflow { get; }

	private ILogger Logger => _logger ??= (_factory = _context.Logs(Workflow.Id)).CreateLogger(Workflow.Kind);

	/// <summary>The store and publisher of a child: they accept everything and keep nothing.</summary>
	private sealed class Detached : IWorkflowStore, IEventPublisher
	{
		public static Detached Instance { get; } = new();

		public void Publish(Event @event)
		{
		}

		public Task AddAsync(WorkflowRecord workflow, IReadOnlyList<JobRecord> jobs)
		{
			return Task.CompletedTask;
		}

		public void Save(JobRecord job)
		{
		}

		public Task SaveNowAsync(JobRecord job)
		{
			return Task.CompletedTask;
		}

		public Task SetStatusAsync(WorkflowId id, WorkflowStatus status, DateTimeOffset? finished)
		{
			return Task.CompletedTask;
		}

		public Task<IReadOnlyList<(WorkflowRecord Workflow, IReadOnlyList<JobRecord> Jobs)>> LoadAllAsync()
		{
			return Task.FromResult<IReadOnlyList<(WorkflowRecord, IReadOnlyList<JobRecord>)>>([]);
		}

		public Task DeleteAsync(WorkflowId id)
		{
			return Task.CompletedTask;
		}

		public Task FlushAsync()
		{
			return Task.CompletedTask;
		}
	}

	#region Control

	/// <summary>Pauses a running workflow; returns once the run has unwound.</summary>
	public async Task<ControlOutcome> PauseAsync()
	{
		CancellationTokenSource? cts;
		Task run;
		lock (_lock)
		{
			if (!Workflow.TryRequest(StopReason.Pause, out _))
				return ControlOutcome.NotAllowed;

			cts = _cts;
			run = _run;
		}

		cts?.Cancel();
		await run.ConfigureAwait(false);
		return Workflow.Status == WorkflowStatus.Paused ? ControlOutcome.Done : ControlOutcome.NotAllowed;
	}

	/// <summary>Resumes a paused workflow; unfinished jobs continue from their saved state.</summary>
	public Task<ControlOutcome> ResumeAsync()
	{
		return Task.FromResult(TryBegin(WorkflowStatus.Paused) ? ControlOutcome.Done : ControlOutcome.NotAllowed);
	}

	/// <summary>Stops a workflow that has not finished; returns once its jobs are cancelled and discarded.</summary>
	public async Task<ControlOutcome> StopAsync()
	{
		CancellationTokenSource? cts;
		Task run;
		bool idle;
		lock (_lock)
		{
			if (!Workflow.TryRequest(StopReason.Stop, out idle))
				return ControlOutcome.NotAllowed;

			cts = _cts;
			if (idle)
				_run = Task.Run(FinishStopAsync);

			run = _run;
		}

		if (!idle)
			cts?.Cancel();

		await run.ConfigureAwait(false);

		return Workflow.Status == WorkflowStatus.Cancelled ? ControlOutcome.Done : ControlOutcome.NotAllowed;
	}

	/// <summary>A task that completes when the current run, if any, has unwound.</summary>
	public Task WaitIdleAsync()
	{
		lock (_lock)
		{
			return _run;
		}
	}

	#endregion

	#region Observer

	/// <summary>A job set its state: persists it and publishes the progress.</summary>
	internal async Task SavedAsync(Job job, JobProgress progress, bool durable)
	{
		var record = ToRecord(job);
		if (durable)
			await _context.Store.SaveNowAsync(record).ConfigureAwait(false);
		else
			_context.Store.Save(record);

		Publish(job, progress);
	}

	/// <summary>A job shows progress that is not saved.</summary>
	internal void Shown(Job job, JobProgress progress)
	{
		Publish(job, progress);
	}

	private void Publish(Job job, JobProgress progress)
	{
		_context.Events.Publish(new JobProgressed(Workflow.Id, job.Index, progress.Phase, progress.Current,
			progress.Total));
	}

	#endregion

	#region Runtime support

	internal async Task AddToStoreAsync()
	{
		await _context.Store.AddAsync(ToRecord(), [.. Workflow.Jobs.Select(ToRecord)]).ConfigureAwait(false);
		_context.Events.Publish(new WorkflowAdded(Workflow.ToView()));
	}

	internal bool Begin()
	{
		return TryBegin(WorkflowStatus.Pending);
	}

	/// <summary>
	///     Applies the stored statuses and states; anything that was running becomes paused, and a stop that a crash
	///     interrupted is finished.
	/// </summary>
	internal async Task RestoreAsync(WorkflowRecord record, IReadOnlyList<JobRecord> jobs)
	{
		Workflow.Restore(record.Status, record.Created, record.Finished);

		foreach (var stored in jobs.Where(stored => stored.Index >= 0 && stored.Index < Workflow.Jobs.Count))
		{
			var job = Workflow.Jobs[stored.Index];
			if (job.StateType is { } type && stored.State.Length > 0)
				job.Restore(_context.Codec.Read(type, stored.State));

			Workflow.SetJobStatus(job, stored.Status);
		}

		if (record.Status is WorkflowStatus.Complete or WorkflowStatus.Failed or WorkflowStatus.Cancelled)
		{
			foreach (var job in Workflow.Jobs.Where(job =>
				         job.Status is JobStatus.Pending or JobStatus.Running or JobStatus.Paused))
				await SetJobStatusAsync(job, JobStatus.Cancelled).ConfigureAwait(false);

			return;
		}

		if (Workflow.Jobs.Any(job => job.Status == JobStatus.Cancelled))
		{
			await FinishStopAsync().ConfigureAwait(false);
			return;
		}

		foreach (var job in Workflow.Jobs.Where(job => job.Status == JobStatus.Running))
			await SetJobStatusAsync(job, JobStatus.Paused).ConfigureAwait(false);

		if (record.Status != WorkflowStatus.Paused)
			await SetStatusAsync(WorkflowStatus.Paused).ConfigureAwait(false);
	}

	/// <summary>Runs the hooks and the graph of a run; used directly by a parent for a child workflow.</summary>
	private async Task<WorkflowStatus> ExecuteAsync(CancellationToken ct)
	{
		try
		{
			await Workflow.OnRunStartingAsync(ct).ConfigureAwait(false);
			await LoopAsync(ct).ConfigureAwait(false);
			ct.ThrowIfCancellationRequested();
			return Workflow.Outcome;
		}
		finally
		{
			try
			{
				await Workflow.OnRunEndedAsync().ConfigureAwait(false);
			}
			catch (Exception ex)
			{
				Logger.LogError(ex, "Workflow {Name} failed to end its run cleanly.", Workflow.Name);
			}
		}
	}

	/// <summary>Cancels every job that has not finished, discarding the partial work of those that started.</summary>
	private async ValueTask CancelJobsAsync()
	{
		foreach (var job in Workflow.Jobs.Where(job =>
			         job.Status is JobStatus.Pending or JobStatus.Running or JobStatus.Paused))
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
			if (!Workflow.TryBegin(from))
				return false;

			_cts?.Dispose();
			_cts = new CancellationTokenSource();
			ct = _cts.Token;
			_run = idle.Task;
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
		using var scope = Logger.BeginScope(new Dictionary<string, object>
			{ [WorkflowLog.WorkflowId] = Workflow.Id.ToString() });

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
			Logger.LogError(ex, "Workflow {Name} failed outside its jobs.", Workflow.Name);
			foreach (var job in Workflow.Jobs.Where(job => job.Status == JobStatus.Pending))
				await SetJobStatusAsync(job, JobStatus.Skipped).ConfigureAwait(false);

			outcome = WorkflowStatus.Failed;
		}

		if (outcome is null && Workflow.Reason == StopReason.Stop)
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
				foreach (var job in Workflow.Jobs)
					if (await TryScheduleAsync(job, started, ct).ConfigureAwait(false) is { } task)
						running.Add(task);

			if (running.Count == 0)
				return;

			running.Remove(await Task.WhenAny(running).ConfigureAwait(false));
		}
	}

	private async Task<Task?> TryScheduleAsync(Job job, HashSet<Job> started, CancellationToken ct)
	{
		if (started.Contains(job))
			return null;

		try
		{
			switch (Workflow.Evaluate(job))
			{
				case JobReadiness.Wait:
					return null;
				case JobReadiness.Skip:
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
				lease = await _context.Gate.AcquireAsync(ct).ConfigureAwait(false);

			await SetJobStatusAsync(job, JobStatus.Running).ConfigureAwait(false);
			using (Logger.BeginScope(new Dictionary<string, object> { [WorkflowLog.JobIndex] = job.Index }))
			{
				if (job is SubWorkflowJob sub)
					await RunChildAsync(sub, ct).ConfigureAwait(false);
				else
					await job.RunAsync(RunOf(job, recovery), ct).ConfigureAwait(false);
			}

			await SetJobStatusAsync(job, JobStatus.Complete).ConfigureAwait(false);
		}
		catch (OperationCanceledException) when (ct.IsCancellationRequested)
		{
			await InterruptAsync(job).ConfigureAwait(false);
		}
		catch (Exception ex)
		{
			Logger.LogError(ex, "Job {Job} of workflow {Name} failed.", job.Index, Workflow.Name);
			await SetJobStatusAsync(job, JobStatus.Failed).ConfigureAwait(false);
		}
		finally
		{
			lease?.Dispose();
		}
	}

	private async Task RunChildAsync(SubWorkflowJob sub, CancellationToken ct)
	{
		var child = new WorkflowRunner(sub.Child, this);
		using var _ = ct.Register(() => sub.Child.InheritReason(Workflow));

		var outcome = await child.ExecuteAsync(ct).ConfigureAwait(false);
		if (outcome == WorkflowStatus.Failed)
			throw new InvalidOperationException($"Sub-workflow '{sub.Child.Name}' failed.");
	}

	private LoggedRun RunOf(Job job, bool recovery)
	{
		return new LoggedRun(Logger, recovery);
	}

	/// <summary>A job's run was cancelled: a stop cancels and discards it, a pause leaves it to continue later.</summary>
	private async Task InterruptAsync(Job job)
	{
		if (Workflow.Reason == StopReason.Stop)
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
			await Workflow.OnFinishedAsync().ConfigureAwait(false);
		}
		catch (Exception ex)
		{
			Logger.LogError(ex, "Workflow {Name} failed to clean up after finishing.", Workflow.Name);
		}
	}

	private async Task DiscardAsync(Job job)
	{
		try
		{
			if (job is SubWorkflowJob sub)
				await new WorkflowRunner(sub.Child, this).CancelJobsAsync().ConfigureAwait(false);
			else
				await job.DiscardAsync(RunOf(job, false)).ConfigureAwait(false);
		}
		catch (Exception ex)
		{
			Logger.LogError(ex, "Job {Job} of workflow {Name} failed to discard its partial work.", job.Index,
				Workflow.Name);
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
		Workflow.SetJobStatus(job, status);
		try
		{
			await _context.Store.SaveNowAsync(ToRecord(job)).ConfigureAwait(false);
		}
		catch (Exception ex)
		{
			// The in-memory status stays authoritative: a failing store must not leave the job task faulted
			// and the workflow believing the job is still running.
			Logger.LogError(ex, "Job {Job} of workflow {Name} could not persist status {Status}.", job.Index,
				Workflow.Name, status);
		}

		_context.Events.Publish(new JobStatusChanged(Workflow.Id, job.Index, status));
	}

	private Task SetStatusAsync(WorkflowStatus status)
	{
		Workflow.SetStatus(status, _context.Clock.GetUtcNow());
		return WriteStatusAsync();
	}

	private async Task WriteStatusAsync()
	{
		var status = Workflow.Status;
		try
		{
			await _context.Store.SetStatusAsync(Workflow.Id, status, Workflow.Finished).ConfigureAwait(false);
		}
		catch (Exception ex)
		{
			Logger.LogError(ex, "Workflow {Name} could not persist status {Status}.", Workflow.Name, status);
		}

		_context.Events.Publish(new WorkflowStatusChanged(Workflow.Id, status));
	}

	private WorkflowRecord ToRecord()
	{
		var input = Workflow.Input;
		return new WorkflowRecord(Workflow.Id, Workflow.Kind, Workflow.Name,
			_context.Codec.Write(input, input.GetType()),
			Workflow.Status, Workflow.Created, Workflow.Finished);
	}

	private JobRecord ToRecord(Job job)
	{
		var state = job.BoxedState is { } boxed ? _context.Codec.Write(boxed, job.StateType!) : "";
		return new JobRecord(Workflow.Id, job.Index, job.Kind, job.Status, state, _context.Clock.GetUtcNow());
	}

	#endregion
}