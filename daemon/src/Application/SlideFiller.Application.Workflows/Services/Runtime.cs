/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Workflows
 * File: Runtime.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.Logging;
using SlideFiller.Application.Logging.Models;
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Application.Storage.Ports;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Application.Workflows.Models;
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Domain.Workflows.Workflows;
using SlideFiller.Shared;

namespace SlideFiller.Application.Workflows.Services;

/// <summary>
///     The one scheduler: it holds every live run and decides which jobs are at work.
/// </summary>
/// <remarks>
///     One lock covers the queue, the statuses and the executions, and nothing is awaited inside it. Events are published
///     and changes are handed to the store inside it, so their order is the order of the changes. A status a client can
///     see changes in the same step that ends the execution and frees its place, before the event goes out.
/// </remarks>
public sealed class Runtime(
	IWorkflowStore store,
	IStateCodec codec,
	IEventPublisher events,
	IRunLogFactory logs,
	IWorkspace workspace,
	IFileStore files,
	PlaceLimit places,
	TimeProvider clock,
	IEnumerable<IWorkflowFactory> factories,
	ILogger<Runtime> logger)
{
	private readonly Dictionary<string, IWorkflowFactory> _factories = factories.ToDictionary(factory => factory.Kind);
	private readonly Lock _lock = new();
	private readonly Dictionary<WorkflowId, LiveRun> _runs = [];
	private int _busy;
	private bool _closed;
	private long _lastOrder;
	private TaskCompletionSource? _quiet;
	private bool _requeued;

	/// <summary>Gets every live run.</summary>
	public IReadOnlyCollection<Workflow> All
	{
		get
		{
			lock (_lock)
			{
				return [.. _runs.Values.Select(run => run.Workflow)];
			}
		}
	}

	/// <summary>Gets whether a job is at work or waits for a place.</summary>
	public bool IsBusy
	{
		get
		{
			lock (_lock)
			{
				return _busy > 0 || (!_closed && _runs.Values.Any(run =>
					run.Workflow.Status is Status.Pending or Status.Running));
			}
		}
	}

	/// <summary>Gets every run as it stands: the queue first, then the others by age.</summary>
	public IReadOnlyList<WorkflowView> List()
	{
		lock (_lock)
		{
			return
			[
				.. _runs.Values
					.OrderBy(run => run.Workflow.Order ?? long.MaxValue)
					.ThenBy(run => run.Workflow.Created)
					.Select(View)
			];
		}
	}

	/// <summary>Completes when no job is at work and no run is cleaning up.</summary>
	public Task WaitIdleAsync()
	{
		lock (_lock)
		{
			return _busy == 0
				? Task.CompletedTask
				: (_quiet ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
		}
	}

	/// <summary>Stores a new run, puts it last in the queue and starts what has a place.</summary>
	/// <exception cref="Exception">The store rejects the run; it is then unknown.</exception>
	public async Task<Workflow> StartAsync(Workflow workflow)
	{
		ArgumentNullException.ThrowIfNull(workflow);
		var run = Prepare(workflow);
		WorkflowRecord record;
		List<JobRecord> jobs;
		lock (_lock)
		{
			if (_runs.ContainsKey(workflow.Id))
				throw new InvalidOperationException($"Workflow {workflow.Id} is already in the runtime.");

			workflow.Model.Created = clock.GetUtcNow();
			workflow.Model.Order = _lastOrder + 1;
			record = Record(run);
			jobs = [.. workflow.Jobs.Select(job => Record(run, job))];
		}

		await store.AddAsync(record, jobs).ConfigureAwait(false);

		lock (_lock)
		{
			workflow.Model.Order = null;
			Place(run);
			_runs.Add(workflow.Id, run);
			var view = View(run);
			run.Published = view with { Jobs = [] };
			foreach (var job in workflow.Jobs) job.Published = job.ToView();
			events.Publish(new WorkflowAdded(view));
			run.Log.Write(LogLevel.Information, new WorkflowStarted(workflow.Jobs.Count));
			Touch(run);
			Dispatch();
		}

		return workflow;
	}

	#region Commands

	/// <summary>Pauses runs; answers in request order.</summary>
	public IReadOnlyList<Outcome> Pause(IReadOnlyList<WorkflowId> ids)
	{
		return Command(ids, id => EachJob(id, PauseJob, new WorkflowPaused()));
	}

	/// <summary>Resumes runs; answers in request order.</summary>
	public IReadOnlyList<Outcome> Resume(IReadOnlyList<WorkflowId> ids)
	{
		return Command(ids, id => EachJob(id, ResumeJob, new WorkflowResumed()));
	}

	/// <summary>Stops runs; answers in request order.</summary>
	public IReadOnlyList<Outcome> Stop(IReadOnlyList<WorkflowId> ids)
	{
		return Command(ids, id => EachJob(id, StopJob, new WorkflowStopped()));
	}

	/// <summary>Pauses jobs; answers in request order.</summary>
	public IReadOnlyList<Outcome> PauseJobs(IReadOnlyList<JobRef> jobs)
	{
		return Command(jobs, id => OneJob(id, PauseJob));
	}

	/// <summary>Resumes jobs; answers in request order.</summary>
	public IReadOnlyList<Outcome> ResumeJobs(IReadOnlyList<JobRef> jobs)
	{
		return Command(jobs, id => OneJob(id, ResumeJob));
	}

	/// <summary>Stops jobs; answers in request order.</summary>
	public IReadOnlyList<Outcome> StopJobs(IReadOnlyList<JobRef> jobs)
	{
		return Command(jobs, id => OneJob(id, StopJob));
	}

	/// <summary>Deletes runs, stopping those that are not over; they are gone from the store when the task completes.</summary>
	public async Task<IReadOnlyList<Outcome>> DeleteAsync(IReadOnlyList<WorkflowId> ids)
	{
		var accepted = new List<WorkflowId>();
		var outcomes = Command(ids, id =>
		{
			if (!_runs.TryGetValue(id, out var run)) return Outcome.NotFound;

			accepted.Add(id);
			Delete(run);
			return Outcome.Accepted;
		});

		foreach (var id in accepted) await store.DeleteAsync(id).ConfigureAwait(false);
		return outcomes;
	}

	/// <summary>Deletes ended jobs; they are gone from the store when the task completes.</summary>
	public async Task<IReadOnlyList<Outcome>> DeleteJobsAsync(IReadOnlyList<JobRef> jobs)
	{
		var marked = new List<(LiveRun Run, JobId Job)>();
		var outcomes = new List<Outcome>();
		var emptied = new List<WorkflowId>();
		var rows = new List<(WorkflowId Run, List<JobId> Jobs)>();
		lock (_lock)
		{
			outcomes.AddRange(jobs.Select(job => DeleteJob(job, marked)));
			foreach (var group in marked.GroupBy(item => item.Run, item => item.Job))
				if (group.Key.Workflow.Jobs.All(job => job.Deleting))
					emptied.Add(group.Key.Workflow.Id);
				else
					rows.Add((group.Key.Workflow.Id, [.. group]));
			Dispatch();
		}

		foreach (var id in emptied) await store.DeleteAsync(id).ConfigureAwait(false);
		foreach (var (run, ids) in rows) await store.DeleteJobsAsync(run, ids).ConfigureAwait(false);
		return outcomes;
	}

	/// <summary>Moves runs together to just before another one; <see langword="null" /> for the end.</summary>
	public Outcome Reorder(IReadOnlyList<WorkflowId> ids, WorkflowId? before)
	{
		lock (_lock)
		{
			var runs = _runs.Values.OrderBy(run => run.Workflow.Order ?? long.MaxValue).ToList();
			var outcome = Queue.Move(runs, run => run.Workflow.Id, ids, before,
				run => run.Workflow.Status.IsQueued);
			if (outcome != Outcome.Accepted) return outcome;

			_lastOrder = 0;
			foreach (var run in runs.Where(run => run.Workflow.Order is not null))
			{
				run.Workflow.Model.Order = ++_lastOrder;
				run.Published = Row(run);
				store.Save(Record(run));
			}

			PublishQueue();
			Dispatch();
			return outcome;
		}
	}

	/// <summary>Moves jobs of a run together to just before another one; <see langword="null" /> for the end.</summary>
	public Outcome ReorderJobs(WorkflowId id, IReadOnlyList<JobId> ids, JobId? before)
	{
		lock (_lock)
		{
			if (!_runs.TryGetValue(id, out var run)) return Outcome.NotFound;

			var outcome = run.Workflow.Move(ids, before);
			if (outcome != Outcome.Accepted) return outcome;

			foreach (var job in run.Workflow.Jobs)
			{
				job.Published = job.ToView();
				store.Save(Record(run, job));
			}

			var queued = run.Workflow.Jobs.Where(job => job.Status.IsQueued).ToList();
			events.Publish(new JobsReordered(id, [.. queued.Select(job => job.Id)]));
			// A client numbers the list by position. Jobs that left the queue keep their numbers, so where one stands
			// before a job, the job's own row tells the right one.
			for (var i = 0; i < queued.Count; i++)
				if (queued[i].Published is { } view && view.Order != i + 1)
					events.Publish(new JobChanged(id, view));
			Dispatch();
			return outcome;
		}
	}

	/// <summary>Applies the current number of places.</summary>
	public void Rebalance()
	{
		lock (_lock)
		{
			Dispatch();
		}
	}

	#endregion

	#region Lifetime

	/// <summary>Loads every stored run. What waited or ran is paused: nothing goes on by itself.</summary>
	public async Task RecoverAsync(CancellationToken ct)
	{
		var stored = await store.LoadAllAsync().ConfigureAwait(false);
		lock (_lock)
		{
			_lastOrder = Math.Max(_lastOrder, stored.Max(run => run.Workflow.Order) ?? 0);
		}

		var recovered = 0;
		foreach (var (record, jobs) in stored.OrderBy(run => run.Workflow.Created))
		{
			ct.ThrowIfCancellationRequested();
			if (!_factories.TryGetValue(record.Kind, out var factory))
			{
				logger.LogWarning("Workflow {Id} has the unknown kind {Kind} and was skipped.", record.Id, record.Kind);
				continue;
			}

			try
			{
				var workflow = factory.Restore(record);
				Restore(workflow, record, jobs);
				if (workflow.Jobs.Count == 0)
				{
					await store.DeleteAsync(record.Id).ConfigureAwait(false);
					continue;
				}

				var run = Prepare(workflow);
				lock (_lock)
				{
					_runs.Add(workflow.Id, run);
					Place(run);
					run.Over = workflow.Status.IsOver;
					var view = View(run);
					run.Published = view with { Jobs = [] };
					store.Save(Record(run));
					foreach (var job in workflow.Jobs)
					{
						job.Published = job.ToView();
						store.Save(Record(run, job));
					}

					events.Publish(new WorkflowAdded(view));
				}

				recovered++;
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				logger.LogError(ex, "Workflow {Id} of kind {Kind} could not be restored and was skipped.", record.Id,
					record.Kind);
			}
		}

		logger.LogInformation("Recovered {Count} workflows.", recovered);
	}

	/// <summary>Starts nothing any more, pauses what waits or runs, waits until it has saved, and flushes the store.</summary>
	public async Task ShutdownAsync()
	{
		lock (_lock)
		{
			_closed = true;
			foreach (var run in _runs.Values.ToList())
				if (run.Workflow.Jobs.Count(job => PauseJob(run, job, false) == Outcome.Accepted) > 0)
					run.Log.Write(LogLevel.Information, new WorkflowPaused());
			Dispatch();
		}

		await WaitIdleAsync().ConfigureAwait(false);
		await store.FlushAsync().ConfigureAwait(false);
	}

	#endregion

	#region Jobs report

	// Jobs that were asked to end and have not yet.
	internal IReadOnlyList<Job> Interrupted
	{
		get
		{
			lock (_lock)
			{
				return
				[
					.. _runs.Values.SelectMany(run => run.Workflow.Jobs)
						.Where(job => job.Execution is { Interruption: not Interruption.None })
				];
			}
		}
	}

	internal async Task SaveAsync<TState>(Job<TState> job, TState state, int warnings) where TState : struct
	{
		var run = job.Run!;
		Task write;
		lock (_lock)
		{
			job.Model.State = state;
			job.Model.Warnings = warnings;
			write = store.SaveNowAsync(Record(run, job));
		}

		await write.ConfigureAwait(false);

		lock (_lock)
		{
			job.Reset();
			Publish(run, job);
			Touch(run);
		}
	}

	internal void Show(Job job, JobProgress progress, int warnings)
	{
		lock (_lock)
		{
			var warned = job.ShownWarnings != warnings;
			job.Shown = progress;
			job.ShownWarnings = warnings;
			Publish(job.Run!, job);
			if (warned) Touch(job.Run!);
		}
	}

	#endregion

	#region Commands on one job

	private IReadOnlyList<Outcome> Command<T>(IReadOnlyList<T> items, Func<T, Outcome> apply)
	{
		lock (_lock)
		{
			// Each item is judged before anything starts, so one item cannot start what the next one is about.
			Outcome[] outcomes = [.. items.Select(apply)];
			if (_requeued) PublishQueue();
			_requeued = false;
			Dispatch();
			return outcomes;
		}
	}

	private Outcome OneJob(JobRef id, Func<LiveRun, Job, bool, Outcome> command)
	{
		return Find(id) is var (run, job) ? command(run, job, true) : Outcome.NotFound;
	}

	private Outcome EachJob(WorkflowId id, Func<LiveRun, Job, bool, Outcome> command, LogContent told)
	{
		if (!_runs.TryGetValue(id, out var run)) return Outcome.NotFound;

		Outcome[] outcomes = [.. run.Workflow.Jobs.Select(job => command(run, job, false))];
		if (!outcomes.Contains(Outcome.Accepted)) return Outcome.NotAllowed;

		run.Log.Write(LogLevel.Information, told);
		return Outcome.Accepted;
	}

	private (LiveRun Run, Job Job)? Find(JobRef id)
	{
		return _runs.TryGetValue(id.Workflow, out var run) &&
		       run.Workflow.Jobs.FirstOrDefault(job => job.Id == id.Job) is { } found
			? (run, found)
			: null;
	}

	private Outcome PauseJob(LiveRun run, Job job, bool alone)
	{
		if (run.Deleting || job.Deleting || !job.Status.CanPause) return Outcome.NotAllowed;

		if (job.Execution is { } execution)
		{
			if (!execution.Interrupt(Interruption.Pause)) return Outcome.NotAllowed;
			execution.Alone = alone;
		}
		else
		{
			job.Waiting = false;
			Enter(job, Status.Paused);
			if (alone) job.Log.Write(LogLevel.Information, new JobPaused());
			Changed(run, job);
		}

		return Outcome.Accepted;
	}

	private Outcome ResumeJob(LiveRun run, Job job, bool alone)
	{
		// A job with an execution is still unwinding or dropping its work.
		if (run.Deleting || job.Deleting || !job.Status.CanResume || job.Execution is not null)
			return Outcome.NotAllowed;

		if (run.Workflow.Jobs.All(other => other.Status is not (Status.Pending or Status.Running)))
			run.Workflow.Model.Attempt++;
		_requeued |= run.Workflow.Order is null;
		job.Waiting = false;
		job.Model.Resume();
		job.Reset();
		Changed(run, job);
		return Outcome.Accepted;
	}

	private Outcome StopJob(LiveRun run, Job job, bool alone)
	{
		if (run.Deleting || job.Deleting) return Outcome.Accepted;
		if (!job.Status.CanStop) return Outcome.NotAllowed;

		var execution = Interrupt(run, job, Interruption.Stop);
		execution.Alone = alone;
		return Outcome.Accepted;
	}

	private Outcome DeleteJob(JobRef id, List<(LiveRun, JobId)> marked)
	{
		if (Find(id) is not var (run, job)) return Outcome.NotFound;
		if (run.Deleting || job.Deleting) return Outcome.Accepted;
		if (!job.Status.CanDelete) return Outcome.NotAllowed;

		job.Deleting = true;
		marked.Add((run, job.Id));
		if (job.Status == Status.Failed || job.Execution is not null) Interrupt(run, job, Interruption.Delete);
		else Remove(run, job);
		return Outcome.Accepted;
	}

	private void Delete(LiveRun run)
	{
		if (run.Deleting) return;

		run.Deleting = true;
		foreach (var job in run.Workflow.Jobs)
			if (job.Execution is not null || job.Status.CanStop)
				Interrupt(run, job, Interruption.Delete);
		if (run.Active == 0) Remove(run);
	}

	// An idle job gets an execution that only drops its unfinished work.
	private Execution Interrupt(LiveRun run, Job job, Interruption reason)
	{
		if (job.Execution is { } execution)
		{
			execution.Interrupt(reason);
			return execution;
		}

		job.Waiting = false;
		job.Execution = execution = new Execution(false, reason);
		Launch(run, job, execution);
		return execution;
	}

	#endregion

	#region Scheduling

	// Gives the places to the first jobs of the queue. Called, under the lock, after every change.
	private void Dispatch()
	{
		if (!_closed)
		{
			var limit = Math.Max(1, places());
			var all = _runs.Values.SelectMany(run => run.Workflow.Jobs.Select(job => (Run: run, Job: job))).ToList();
			var leaving = all
				.Where(item => item.Run.Deleting || item.Job.Deleting ||
				               item.Job.Execution is { Interruption: >= Interruption.Pause })
				.Select(item => item.Job.Model)
				.ToHashSet();
			var placed = Queue.Placed(_runs.Values.Select(run => run.Workflow.Model), limit, leaving.Contains);

			foreach (var (_, job) in all)
				if (job is { Status: Status.Running, Execution: { Interruption: Interruption.None } execution } &&
				    !placed.Contains(job.Model))
					execution.Interrupt(Interruption.Yield);

			// Those that still unwind keep their places until they have ended.
			var taken = all.Count(item => item.Job.Execution is { HoldsPlace: true });
			foreach (var model in placed)
			{
				var (run, job) = all.First(item => item.Job.Model == model);
				if (job is not { Status: Status.Pending, Execution: null }) continue;
				if (taken++ >= limit) break;
				Start(run, job);
			}

			foreach (var (run, job) in all)
				if (job is { Status: Status.Pending, Execution: null, Waiting: false, Deleting: false } && !run.Deleting)
				{
					job.Waiting = true;
					job.Log.Write(LogLevel.Information, new JobWaiting());
				}
		}

		foreach (var run in _runs.Values)
			if (run.Active == 0 && run.Idle.IsCompleted)
				run.File.Close();
	}

	private void Start(LiveRun run, Job job)
	{
		var execution = new Execution(true);
		job.Execution = execution;
		job.Waiting = false;
		Enter(job, Status.Running);
		job.Log.Write(LogLevel.Information, job.Ran ? new JobResumed() : new JobStarted());
		job.Ran = true;
		Launch(run, job, execution);
		Changed(run, job);
	}

	private void Launch(LiveRun run, Job job, Execution execution)
	{
		run.Active++;
		_busy++;
		var idle = run.Idle;
		_ = Task.Run(() => ExecuteAsync(run, job, execution, idle));
	}

	private async Task ExecuteAsync(LiveRun run, Job job, Execution execution, Task idle)
	{
		await idle.ConfigureAwait(false);

		Problem? problem = null;
		Exception? error = null;
		var interrupted = !execution.HoldsPlace;
		if (execution.HoldsPlace)
			try
			{
				execution.Token.ThrowIfCancellationRequested();
				problem = await job.RunAsync(execution.Token).ConfigureAwait(false);
			}
			catch (OperationCanceledException) when (execution.Token.IsCancellationRequested)
			{
				interrupted = true;
			}
			catch (ProblemException ex)
			{
				problem = ex.Problem;
				error = ex;
			}
			catch (Exception ex)
			{
				problem = new UnexpectedProblem(ex.Message);
				error = ex;
			}

		var discarded = false;
		while (true)
		{
			lock (_lock)
			{
				// A stop or a delete may arrive while the job ends, so this is asked again after dropping the work.
				var drop = execution.Interruption >= Interruption.Stop && (interrupted || problem is not null);
				if (discarded || !drop)
				{
					var complete = !interrupted && problem is null;
					End(run, job, execution,
						complete ? Status.Complete :
						execution.Interruption >= Interruption.Stop ? Status.Cancelled :
						problem is not null ? Status.Failed :
						execution.Interruption == Interruption.Yield ? Status.Pending : Status.Paused,
						problem, error);
					return;
				}
			}

			discarded = true;
			try
			{
				await job.DiscardAsync().ConfigureAwait(false);
			}
			catch (Exception ex)
			{
				job.Log.Write(LogLevel.Warning, "The unfinished work could not be dropped.", ex);
			}
		}
	}

	// The execution, its place and the visible status go in one step; only then does anything hear of it.
	private void End(LiveRun run, Job job, Execution execution, Status status, Problem? problem, Exception? error)
	{
		job.Execution = null;
		run.Active--;

		if (job.Deleting)
		{
			Remove(run, job);
		}
		else
		{
			Enter(job, status, problem);
			job.Reset();
			if (status == Status.Failed)
				run.Workflow.LogFailure(job, problem!, error);
			else if (execution.Alone && status == Status.Paused)
				job.Log.Write(LogLevel.Information, new JobPaused());
			else if (execution.Alone && status == Status.Cancelled)
				job.Log.Write(LogLevel.Information, new JobStopped());
			Changed(run, job);
		}

		if (run is { Deleting: true, Active: 0 }) Remove(run);
		Dispatch();
		if (run is { Active: 0, Removed: false })
			GoIdle(run, run.Workflow.Status is Status.Complete or Status.Cancelled);
		Done();
	}

	private void GoIdle(LiveRun run, bool over)
	{
		_busy++;
		var previous = run.Idle;
		run.Idle = Task.Run(() => IdleAsync(run, previous, over));
	}

	private async Task IdleAsync(LiveRun run, Task previous, bool over)
	{
		await previous.ConfigureAwait(false);
		try
		{
			await run.Workflow.OnIdleAsync(over).ConfigureAwait(false);
			if (run.Removed)
			{
				run.File.Drop();
				files.DeleteFile(LogPath(run.Workflow.Id));
			}
		}
		catch (Exception ex)
		{
			logger.LogWarning(ex, "Workflow {Id} could not be cleaned up.", run.Workflow.Id);
		}

		lock (_lock)
		{
			if (run.Active == 0) run.File.Close();
			Done();
		}
	}

	private void Done()
	{
		if (--_busy > 0) return;

		_quiet?.TrySetResult();
		_quiet = null;
	}

	#endregion

	#region Changes

	private void Enter(Job job, Status status, Problem? problem = null)
	{
		job.Model.Enter(status, clock.GetUtcNow(), problem);
	}

	private void Changed(LiveRun run, Job job)
	{
		store.Save(Record(run, job));
		Publish(run, job);
		Touch(run);
	}

	private void Publish(LiveRun run, Job job)
	{
		var view = job.ToView();
		if (view == job.Published) return;

		job.Published = view;
		events.Publish(new JobChanged(run.Workflow.Id, view));
	}

	// Gives a run that entered the queue the last place, and takes it from one that left.
	private void Place(LiveRun run)
	{
		var model = run.Workflow.Model;
		var status = run.Workflow.Status;
		if (!status.IsQueued) model.Order = null;
		else model.Order ??= ++_lastOrder;
		_lastOrder = Math.Max(_lastOrder, model.Order ?? 0);
		model.Finished = status.IsOver ? model.Finished ?? clock.GetUtcNow() : null;
	}

	private void Touch(LiveRun run)
	{
		Place(run);
		store.Save(Record(run));

		var row = Row(run);
		if (row != run.Published)
		{
			run.Published = row;
			events.Publish(new WorkflowChanged(row));
		}

		var over = run.Workflow.Status.IsOver;
		if (over && !run.Over && !run.Deleting)
			run.Log.Write(LogLevel.Information, new WorkflowFinished(run.Workflow.Jobs.Count, row.Warnings,
				run.Workflow.Jobs.Count(job => job.Status == Status.Failed)));
		run.Over = over;
	}

	private void Remove(LiveRun run, Job job)
	{
		run.Workflow.Remove(job);
		events.Publish(new JobDeleted(run.Workflow.Id, job.Id));
		if (run.Workflow.Jobs.Count > 0) Touch(run);
		else if (run.Active == 0) Remove(run);
	}

	private void Remove(LiveRun run)
	{
		if (!_runs.Remove(run.Workflow.Id)) return;

		run.Removed = true;
		events.Publish(new WorkflowDeleted(run.Workflow.Id));
		GoIdle(run, true);
	}

	private void PublishQueue()
	{
		events.Publish(new WorkflowsReordered(
		[
			.. _runs.Values.Where(run => run.Workflow.Order is not null)
				.OrderBy(run => run.Workflow.Order)
				.Select(run => run.Workflow.Id)
		]));
	}

	#endregion

	#region Mapping

	private LiveRun Prepare(Workflow workflow)
	{
		var id = workflow.Id;
		var file = new RunFile(
			() => logs.Open(LogPath(id), line => events.Publish(new WorkflowLogWritten(id, line))),
			ex => logger.LogWarning(ex, "The log of workflow {Id} cannot be opened.", id));
		var run = new LiveRun(workflow, file);
		workflow.Runtime = this;
		workflow.RunLog = run.Log;
		foreach (var job in workflow.Jobs) job.Run = run;
		return run;
	}

	private string LogPath(WorkflowId id)
	{
		return WorkflowLog.PathOf(workspace.WorkflowLogFolder, id);
	}

	private void Restore(Workflow workflow, WorkflowRecord record, IReadOnlyList<JobRecord> jobs)
	{
		var rows = jobs.ToDictionary(row => row.Id);
		foreach (var job in workflow.Jobs)
		{
			// The input still names a job that was deleted.
			if (!rows.TryGetValue(job.Id, out var row))
			{
				workflow.Remove(job);
				continue;
			}

			var model = job.Model;
			var goingOn = row.Status is Status.Pending or Status.Running;
			model.Status = goingOn ? Status.Paused : row.Status;
			model.Order = row.Order;
			model.Attempt = row.Attempt;
			model.Warnings = row.Warnings;
			model.Finished = row.Finished;
			model.Error = row.Error is null ? null : codec.Read<Problem>(row.Error);
			job.ReadState(codec, row.State);
			job.Reset();
		}

		workflow.Sort();
		workflow.Model.Created = record.Created;
		workflow.Model.Attempt = record.Attempt;
		workflow.Model.Order = record.Order;
		workflow.Model.Finished = record.Finished;
	}

	private WorkflowRecord Record(LiveRun run)
	{
		var workflow = run.Workflow;
		return new WorkflowRecord(workflow.Id, workflow.Kind, workflow.Name,
			run.Input ??= codec.Write(workflow.Input, workflow.Input.GetType()), workflow.Order, workflow.Attempt,
			workflow.Created, workflow.Finished);
	}

	private JobRecord Record(LiveRun run, Job job)
	{
		return new JobRecord(run.Workflow.Id, job.Id, job.Kind, job.Status, job.Model.Order, job.Attempt, job.Warnings,
			job.Finished, job.Error is null ? null : codec.Write(job.Error), job.WriteState(codec), clock.GetUtcNow());
	}

	// The run without its jobs.
	private static WorkflowView Row(LiveRun run)
	{
		var workflow = run.Workflow;
		return new WorkflowView(workflow.Id, workflow.Kind, workflow.Name, workflow.Status, workflow.Order,
			workflow.Created, workflow.Finished, workflow.Attempt, workflow.Jobs.Sum(job => job.ShownWarnings), []);
	}

	private static WorkflowView View(LiveRun run)
	{
		return Row(run) with { Jobs = [.. run.Workflow.Jobs.Select(job => job.ToView())] };
	}

	#endregion
}
