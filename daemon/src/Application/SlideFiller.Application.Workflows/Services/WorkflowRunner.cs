/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Workflows
 * File: WorkflowRunner.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.Logging;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Application.Workflows.Models;
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Domain.Workflows.Workflows;

namespace SlideFiller.Application.Workflows.Services;

/// <summary>
///     Runs one <see cref="Workflow" />: it starts its jobs, takes their gate slots, writes to the store, publishes the
///     events and keeps the log. The workflow holds the definition and the rules; the runner does everything that
///     touches the outside.
/// </summary>
/// <remarks>
///     Every job runs on its own: pausing, stopping or failing one leaves the others alone. Pausing or stopping the
///     workflow does it to each job. The workflow is running while any job is; when none is left, its status follows
///     from the statuses of its jobs.
/// </remarks>
public sealed class WorkflowRunner
{
	private readonly WorkflowContext _context;
	private readonly Dictionary<Job, Execution> _executions = [];
	private readonly Lock _lock = new();
	private readonly WorkflowRunner? _parent;
	private readonly HashSet<Job> _wanted = [];
	private bool _active;
	private ILoggerFactory? _factory;
	private ILogger? _logger;
	private Task _run = Task.CompletedTask;
	private CancellationTokenSource? _starting;
	private volatile bool _stopping;
	private TaskCompletionSource _wake = new();
	private WorkflowStatus _written;

	/// <summary>Attaches a runner to a workflow that lives in the runtime.</summary>
	/// <param name="workflow">The workflow to run.</param>
	/// <param name="context">The dependencies of the runtime.</param>
	internal WorkflowRunner(Workflow workflow, WorkflowContext context)
	{
		Workflow = workflow;
		_context = context;
		_written = workflow.Status;
		workflow.Runner = this;
		workflow.MarkCreated(context.Clock.GetUtcNow());
	}

	/// <summary>Runs a child workflow inside its parent's run: nothing is persisted or published, the log is shared.</summary>
	private WorkflowRunner(Workflow child, WorkflowRunner parent)
		: this(child, parent._context with { Store = Detached.Instance, Events = Detached.Instance })
	{
		_parent = parent;
	}

	/// <summary>The workflow this runner runs.</summary>
	public Workflow Workflow { get; }

	internal ILogger Logger => _parent?.Logger ??
	                           (_logger ??= (_factory = _context.Logs(Workflow.Id)).CreateLogger(Workflow.Kind));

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

	/// <summary>One job at work: being run, or being cancelled while it was idle.</summary>
	private sealed class Execution
	{
		public CancellationTokenSource Cancellation { get; } = new();

		public TaskCompletionSource Ended { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public Interruption Interruption { get; set; }
	}

	/// <summary>What was asked of a job at work.</summary>
	private enum Interruption : byte
	{
		None,
		Pause,
		Stop
	}

	#region Control

	/// <summary>Pauses every running or waiting job; returns once they stopped working.</summary>
	public async Task<ControlOutcome> PauseAsync()
	{
		Execution[] interrupted;
		Task run;
		lock (_lock)
		{
			interrupted = [.. _executions.Values.Where(execution => execution.Interruption == Interruption.None)];
			if (_stopping || !_active || (interrupted.Length == 0 && _wanted.Count == 0))
				return ControlOutcome.NotAllowed;

			_wanted.Clear();
			foreach (var execution in interrupted) execution.Interruption = Interruption.Pause;
			run = _run;
		}

		Cancel(interrupted);
		await run.ConfigureAwait(false);
		return Workflow.IsFinished ? ControlOutcome.NotAllowed : ControlOutcome.Done;
	}

	/// <summary>Resumes every job that is paused, failed or not started; each continues from its saved state.</summary>
	public Task<ControlOutcome> ResumeAsync()
	{
		lock (_lock)
		{
			var unwinding = _executions.Values.Any(execution => execution.Interruption != Interruption.None);
			return Task.FromResult(!unwinding && TryWant(Workflow.Jobs)
				? ControlOutcome.Done
				: ControlOutcome.NotAllowed);
		}
	}

	/// <summary>Stops a workflow that has not finished; returns once its jobs are cancelled and discarded.</summary>
	public async Task<ControlOutcome> StopAsync()
	{
		Execution[] interrupted;
		Task run;
		lock (_lock)
		{
			if (_stopping || Workflow.IsFinished)
				return ControlOutcome.NotAllowed;

			_stopping = true;
			_wanted.Clear();
			interrupted = [.. _executions.Values];
			foreach (var execution in interrupted) execution.Interruption = Interruption.Stop;
			Activate();
			run = _run;
		}

		Cancel(interrupted);
		await run.ConfigureAwait(false);
		return Workflow.Status == WorkflowStatus.Cancelled ? ControlOutcome.Done : ControlOutcome.NotAllowed;
	}

	/// <summary>Pauses one running or waiting job; returns once it stopped working.</summary>
	/// <param name="index">The job index.</param>
	public async Task<ControlOutcome> PauseJobAsync(int index)
	{
		if (Find(index) is not { } job) return ControlOutcome.NotFound;

		Execution? execution;
		lock (_lock)
		{
			if (_executions.TryGetValue(job, out execution))
			{
				if (execution.Interruption != Interruption.None) return ControlOutcome.NotAllowed;
				execution.Interruption = Interruption.Pause;
			}
			else
			{
				if (!_wanted.Remove(job)) return ControlOutcome.NotAllowed;
				if (job.Status == JobStatus.Pending) Workflow.SetJobStatus(job, JobStatus.Paused);
			}
		}

		if (execution is null)
		{
			await WriteJobStatusAsync(job, job.Status).ConfigureAwait(false);
			return ControlOutcome.Done;
		}

		await execution.Cancellation.CancelAsync().ConfigureAwait(false);
		await execution.Ended.Task.ConfigureAwait(false);
		return IsFinished(job) ? ControlOutcome.NotAllowed : ControlOutcome.Done;
	}

	/// <summary>Resumes one job that is paused, failed or not started; it continues from its saved state.</summary>
	/// <param name="index">The job index.</param>
	public Task<ControlOutcome> ResumeJobAsync(int index)
	{
		if (Find(index) is not { } job) return Task.FromResult(ControlOutcome.NotFound);

		lock (_lock)
		{
			return Task.FromResult(TryWant([job]) ? ControlOutcome.Done : ControlOutcome.NotAllowed);
		}
	}

	/// <summary>Stops one job that has not finished; returns once it is cancelled and its partial work discarded.</summary>
	/// <param name="index">The job index.</param>
	public async Task<ControlOutcome> StopJobAsync(int index)
	{
		if (Find(index) is not { } job) return ControlOutcome.NotFound;

		while (true)
		{
			Execution? execution;
			var settled = Task.CompletedTask;
			lock (_lock)
			{
				if (_stopping || IsFinished(job)) return ControlOutcome.NotAllowed;

				if (_executions.TryGetValue(job, out execution))
				{
					if (execution.Interruption == Interruption.Stop) return ControlOutcome.NotAllowed;
					execution.Interruption = Interruption.Stop;
				}
				else
				{
					_wanted.Remove(job);
					execution = new Execution { Interruption = Interruption.Stop };
					_executions.Add(job, execution);
					var idle = !_active;
					Activate();
					if (idle) settled = _run;

					var cancelled = execution;
					_ = Task.Run(() => CancelIdleAsync(job, cancelled));
				}
			}

			await execution.Cancellation.CancelAsync().ConfigureAwait(false);
			await execution.Ended.Task.ConfigureAwait(false);
			await settled.ConfigureAwait(false);
			if (IsFinished(job))
				return job.Status == JobStatus.Cancelled ? ControlOutcome.Done : ControlOutcome.NotAllowed;
			// The job was already unwinding from a pause when the stop came: cancel it now that it is idle.
		}
	}

	/// <summary>A task that completes when the current run, if any, has unwound.</summary>
	public Task WaitIdleAsync()
	{
		lock (_lock)
		{
			return _run;
		}
	}

	private Job? Find(int index)
	{
		return index >= 0 && index < Workflow.Jobs.Count ? Workflow.Jobs[index] : null;
	}

	private static bool IsFinished(Job job)
	{
		return job.Status is JobStatus.Complete or JobStatus.Cancelled or JobStatus.Skipped;
	}

	private void Cancel(Execution[] executions)
	{
		_starting?.Cancel();
		foreach (var execution in executions) execution.Cancellation.Cancel();
	}

	/// <summary>Asks for jobs to run and starts the run loop when needed. The caller holds the lock.</summary>
	/// <returns><see langword="false" /> when none of them can be started.</returns>
	private bool TryWant(IEnumerable<Job> jobs)
	{
		if (_stopping) return false;

		var added = false;
		foreach (var job in jobs.Where(job => !IsFinished(job) && !_executions.ContainsKey(job)))
			added |= _wanted.Add(job);
		if (!added) return false;

		Workflow.SetStatus(WorkflowStatus.Running, default);
		Activate();
		return true;
	}

	/// <summary>Starts the run loop, or wakes it when it is alive. The caller holds the lock.</summary>
	private void Activate()
	{
		if (_active)
		{
			_wake.TrySetResult();
			return;
		}

		_active = true;
		var previous = _run;
		_run = Task.Run(async () =>
		{
			await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
			await RunAsync().ConfigureAwait(false);
		});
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

	/// <summary>Starts every job of a workflow that is new in the runtime.</summary>
	internal void Begin()
	{
		lock (_lock)
		{
			_wanted.UnionWith(Workflow.Jobs.Where(job => !IsFinished(job)));
			Workflow.SetStatus(WorkflowStatus.Running, default);
			Activate();
		}
	}

	/// <summary>
	///     Applies the stored statuses and states; a job that was running becomes paused, and a stop that a crash
	///     interrupted is finished.
	/// </summary>
	internal async Task RestoreAsync(WorkflowRecord record, IReadOnlyList<JobRecord> jobs)
	{
		Workflow.Restore(record.Status, record.Created, record.Finished);
		_written = record.Status;

		foreach (var stored in jobs.Where(stored => stored.Index >= 0 && stored.Index < Workflow.Jobs.Count))
		{
			var job = Workflow.Jobs[stored.Index];
			if (job.StateType is { } type && stored.State.Length > 0)
				job.Restore(_context.Codec.Read(type, stored.State));

			Workflow.SetJobStatus(job, stored.Status);
		}

		if (Workflow.IsFinished)
		{
			if (Workflow.Jobs.All(IsFinished)) return;

			await CancelJobsAsync().ConfigureAwait(false);
			await FinishAsync().ConfigureAwait(false);
			return;
		}

		foreach (var job in Workflow.Jobs.Where(job => job.Status == JobStatus.Running))
			await SetJobStatusAsync(job, JobStatus.Paused).ConfigureAwait(false);

		Workflow.SetStatus(Workflow.Outcome, _context.Clock.GetUtcNow());
		await WriteStatusAsync(Workflow.Status).ConfigureAwait(false);
		if (Workflow.IsFinished) await FinishAsync().ConfigureAwait(false);
		else CloseLogs();
	}

	#endregion

	#region Execution

	private async Task RunAsync()
	{
		WorkflowStatus status;
		// One scope and one open log for the whole run, so what is said while it ends still reaches the file.
		using var scope = Logger.BeginScope(new Dictionary<string, object>
			{ [WorkflowLog.WorkflowId] = Workflow.Id.ToString() });
		try
		{
			do
			{
				if (!_stopping) await CycleAsync().ConfigureAwait(false);
				if (_stopping)
				{
					// Stored first, so a crash from here on finishes the stop instead of leaving half of it.
					await StoreStatusAsync(WorkflowStatus.Cancelled, _context.Clock.GetUtcNow()).ConfigureAwait(false);
					await CancelJobsAsync().ConfigureAwait(false);
				}
			} while (!TrySettle(out status));

			Logger.LogInformation("Workflow {Name} {Ended}", Workflow.Name, status switch
			{
				WorkflowStatus.Paused => "paused",
				WorkflowStatus.Cancelled => "stopped",
				_ => $"ended with status {status}"
			});
			await WriteStatusAsync(status).ConfigureAwait(false);
			if (Workflow.IsFinished) await FinishAsync().ConfigureAwait(false);
		}
		finally
		{
			CloseLogs();
		}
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

		CloseLogs();
	}

	/// <summary>Ends the run with the status its jobs give it, unless something was asked for in the meantime.</summary>
	private bool TrySettle(out WorkflowStatus status)
	{
		lock (_lock)
		{
			status = _stopping ? WorkflowStatus.Cancelled : Workflow.Outcome;
			if (_wanted.Count > 0 || _executions.Count > 0 || (_stopping && !Workflow.Jobs.All(IsFinished)))
				return false;

			Workflow.SetStatus(status, _context.Clock.GetUtcNow());
			_active = false;
			return true;
		}
	}

	/// <summary>Runs the wanted jobs between the two run hooks, until no job is at work.</summary>
	private async Task CycleAsync()
	{
		// Not disposed: a pause may still cancel it just after it ended.
		var starting = new CancellationTokenSource();
		lock (_lock)
		{
			_starting = starting;
		}

		// Without a wanted job this only waits for idle jobs to be cancelled, so there is nothing to open.
		var runs = Workflow.Status == WorkflowStatus.Running;
		try
		{
			if (runs)
			{
				Logger.LogInformation("Workflow {Name} {Began}", Workflow.Name,
					Workflow.Jobs.All(job => job.Status == JobStatus.Pending) ? "started" : "resumed");
				await WriteStatusAsync(WorkflowStatus.Running).ConfigureAwait(false);
				await Workflow.OnRunStartingAsync(starting.Token).ConfigureAwait(false);
			}

			await LoopAsync(runs).ConfigureAwait(false);
		}
		catch (OperationCanceledException) when (starting.IsCancellationRequested)
		{
		}
		catch (Exception ex)
		{
			Logger.LogError(ex, "Workflow {Name} could not start its run.", Workflow.Name);
			Job[] wanted;
			lock (_lock)
			{
				wanted = [.. _wanted];
				_wanted.Clear();
			}

			foreach (var job in wanted)
				await SetJobStatusAsync(job, JobStatus.Failed, ex.Message).ConfigureAwait(false);
		}
		finally
		{
			lock (_lock)
			{
				_starting = null;
			}
		}

		if (!runs) return;

		try
		{
			await Workflow.OnRunEndedAsync().ConfigureAwait(false);
		}
		catch (Exception ex)
		{
			Logger.LogError(ex, "Workflow {Name} failed to end its run cleanly.", Workflow.Name);
		}
	}

	private async Task LoopAsync(bool runs)
	{
		while (true)
		{
			Task wake;
			lock (_lock)
			{
				_wake = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
				wake = _wake.Task;
			}

			foreach (var job in Workflow.Jobs)
				await ScheduleAsync(job, runs).ConfigureAwait(false);

			lock (_lock)
			{
				if (_executions.Count == 0 && !wake.IsCompleted)
				{
					// What is left waits for a job that nobody asked to run.
					if (runs) _wanted.Clear();
					return;
				}
			}

			await wake.ConfigureAwait(false);
		}
	}

	private async Task ScheduleAsync(Job job, bool runs)
	{
		JobReadiness readiness;
		Execution? execution = null;
		try
		{
			lock (_lock)
			{
				if (_stopping) return;
				if (!Workflow.IsOrphan(job) && !(runs && _wanted.Contains(job))) return;

				readiness = Workflow.Evaluate(job);
				if (readiness == JobReadiness.Wait) return;

				_wanted.Remove(job);
				if (readiness == JobReadiness.Ready)
				{
					execution = new Execution();
					_executions.Add(job, execution);
				}
			}
		}
		catch (Exception ex)
		{
			Logger.LogError(ex, "The condition of job {Job} threw.", job.Index);
			lock (_lock)
			{
				_wanted.Remove(job);
			}

			await SetJobStatusAsync(job, JobStatus.Failed, ex.Message).ConfigureAwait(false);
			return;
		}

		if (execution is null)
			await SetJobStatusAsync(job, JobStatus.Skipped).ConfigureAwait(false);
		else
			_ = RunJobAsync(job, execution);
	}

	private async Task RunJobAsync(Job job, Execution execution)
	{
		var ct = execution.Cancellation.Token;
		var recovery = job.Status != JobStatus.Pending;
		IDisposable? lease = null;
		using var scope = Logger.BeginScope(new Dictionary<string, object> { [WorkflowLog.JobIndex] = job.Index });
		try
		{
			if (job.UsesGate)
				lease = await _context.Gate.AcquireAsync(ct).ConfigureAwait(false);

			// Slots are asked for in job order; from here on the job must not hold up the run loop.
			await Task.Yield();

			await SetJobStatusAsync(job, JobStatus.Running).ConfigureAwait(false);
			if (job is SubWorkflowJob sub)
				await RunChildAsync(sub, execution).ConfigureAwait(false);
			else
				await job.RunAsync(RunOf(recovery), ct).ConfigureAwait(false);

			await SetJobStatusAsync(job, JobStatus.Complete).ConfigureAwait(false);
		}
		catch (OperationCanceledException) when (ct.IsCancellationRequested)
		{
			if (execution.Interruption == Interruption.Stop)
				await CancelJobAsync(job).ConfigureAwait(false);
			else if (job.Status is JobStatus.Running or JobStatus.Pending)
				await SetJobStatusAsync(job, JobStatus.Paused).ConfigureAwait(false);
		}
		catch (Exception ex)
		{
			Logger.LogError(ex, "Job {Job} of workflow {Name} failed.", job.Index, Workflow.Name);
			await SetJobStatusAsync(job, JobStatus.Failed, ex.Message).ConfigureAwait(false);
		}
		finally
		{
			lease?.Dispose();
			End(job, execution);
		}
	}

	private async Task CancelIdleAsync(Job job, Execution execution)
	{
		try
		{
			await CancelJobAsync(job).ConfigureAwait(false);
		}
		finally
		{
			End(job, execution);
		}
	}

	/// <summary>A job is no longer at work: the run loop looks again at what can start or whether the run is over.</summary>
	private void End(Job job, Execution execution)
	{
		lock (_lock)
		{
			_executions.Remove(job);
			_wake.TrySetResult();
		}

		execution.Ended.SetResult();
	}

	private async Task RunChildAsync(SubWorkflowJob sub, Execution execution)
	{
		var child = new WorkflowRunner(sub.Child, this);
		child.Begin();
		var ct = execution.Cancellation.Token;
		await using (ct.Register(() =>
			             _ = execution.Interruption == Interruption.Stop ? child.StopAsync() : child.PauseAsync()))
		{
			await child.WaitIdleAsync().ConfigureAwait(false);
		}

		if (sub.Child.Status == WorkflowStatus.Complete) return;

		ct.ThrowIfCancellationRequested();
		throw new InvalidOperationException($"Sub-workflow '{sub.Child.Name}' failed.");
	}

	/// <summary>Cancels every job that has not finished, discarding the partial work of those that started.</summary>
	private async Task CancelJobsAsync()
	{
		foreach (var job in Workflow.Jobs.Where(job => !IsFinished(job)))
			await CancelJobAsync(job).ConfigureAwait(false);
	}

	private async Task CancelJobAsync(Job job)
	{
		if (job.Status != JobStatus.Pending)
			await DiscardAsync(job).ConfigureAwait(false);

		await SetJobStatusAsync(job, JobStatus.Cancelled).ConfigureAwait(false);
	}

	private LoggedRun RunOf(bool recovery)
	{
		return new LoggedRun(Logger, recovery);
	}

	private async Task DiscardAsync(Job job)
	{
		try
		{
			if (job is SubWorkflowJob sub)
				await new WorkflowRunner(sub.Child, this).CancelJobsAsync().ConfigureAwait(false);
			else
				await job.DiscardAsync(RunOf(false)).ConfigureAwait(false);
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

	private async Task SetJobStatusAsync(Job job, JobStatus status, string? error = null)
	{
		job.Error = error;
		Workflow.SetJobStatus(job, status);
		await WriteJobStatusAsync(job, status).ConfigureAwait(false);
	}

	private async Task WriteJobStatusAsync(Job job, JobStatus status)
	{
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

		_context.Events.Publish(new JobStatusChanged(Workflow.Id, job.Index, status, job.Error));
	}

	/// <summary>Persists and publishes a status of the workflow, unless it is the one written last.</summary>
	private async Task WriteStatusAsync(WorkflowStatus status)
	{
		if (_written == status) return;

		_written = status;
		await StoreStatusAsync(status, Workflow.Finished).ConfigureAwait(false);
		_context.Events.Publish(new WorkflowStatusChanged(Workflow.Id, status));
	}

	private async Task StoreStatusAsync(WorkflowStatus status, DateTimeOffset? finished)
	{
		try
		{
			await _context.Store.SetStatusAsync(Workflow.Id, status, finished).ConfigureAwait(false);
		}
		catch (Exception ex)
		{
			Logger.LogError(ex, "Workflow {Name} could not persist status {Status}.", Workflow.Name, status);
		}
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