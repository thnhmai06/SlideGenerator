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
	private readonly Dictionary<string, LiveRun> _runs = new(Naming.Names);

	// The folder forms of the names that live, start or still leave.
	private readonly HashSet<string> _taken = new(StringComparer.OrdinalIgnoreCase);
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

	/// <summary>
	///     Gets whether a run cannot be called <paramref name="name" />: another one has it, or one whose folder would
	///     be the same, until everything that one kept is gone.
	/// </summary>
	public bool IsTaken(string name)
	{
		lock (_lock)
		{
			return _taken.Contains(Naming.FolderName(name));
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
		var slot = Naming.FolderName(workflow.Name);
		lock (_lock)
		{
			if (!_taken.Add(slot))
				throw new InvalidOperationException($"The name '{workflow.Name}' is taken.");

			workflow.Model.Created = clock.GetUtcNow();
			workflow.Model.Order = _lastOrder + 1;
			record = Record(run);
			jobs = [.. workflow.Jobs.Select(job => Record(run, job))];
		}

		try
		{
			// A run that could not be read at start-up may have left a log under this name.
			var log = LogPath(workflow.Name);
			if (files.FileExists(log)) files.DeleteFile(log);
			foreach (var root in (string[])[workspace.CacheRoot, workspace.WorkingRoot])
			{
				var folder = Path.Combine(root, slot);
				if (files.DirectoryExists(folder)) files.DeleteDirectory(folder, true);
			}

			await store.AddAsync(record, jobs).ConfigureAwait(false);
		}
		catch
		{
			lock (_lock)
			{
				_taken.Remove(slot);
			}

			throw;
		}

		lock (_lock)
		{
			workflow.Model.Order = null;
			Place(run);
			_runs.Add(workflow.Name, run);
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
	public IReadOnlyList<Outcome> Pause(IReadOnlyList<string> names)
	{
		return Command(names, name => EachJob(name, PauseJob, new WorkflowPaused()));
	}

	/// <summary>Resumes runs; answers in request order.</summary>
	public IReadOnlyList<Outcome> Resume(IReadOnlyList<string> names)
	{
		return Command(names, name => EachJob(name, ResumeJob, new WorkflowResumed()));
	}

	/// <summary>Stops runs; answers in request order.</summary>
	public IReadOnlyList<Outcome> Stop(IReadOnlyList<string> names)
	{
		return Command(names, name => EachJob(name, StopJob, new WorkflowStopped()));
	}

	/// <summary>Pauses jobs; answers in request order.</summary>
	public IReadOnlyList<Outcome> PauseJobs(IReadOnlyList<JobRef> jobs)
	{
		return Command(jobs, name => OneJob(name, PauseJob));
	}

	/// <summary>Resumes jobs; answers in request order.</summary>
	public IReadOnlyList<Outcome> ResumeJobs(IReadOnlyList<JobRef> jobs)
	{
		return Command(jobs, name => OneJob(name, ResumeJob));
	}

	/// <summary>Stops jobs; answers in request order.</summary>
	public IReadOnlyList<Outcome> StopJobs(IReadOnlyList<JobRef> jobs)
	{
		return Command(jobs, name => OneJob(name, StopJob));
	}

	/// <summary>
	///     Deletes runs, stopping those that are not over. When the task completes their jobs have ended, they are gone
	///     from the store and their names are free again.
	/// </summary>
	public async Task<IReadOnlyList<Outcome>> DeleteAsync(IReadOnlyList<string> names)
	{
		var accepted = new List<(LiveRun Run, TaskCompletionSource Erased)>();
		var outcomes = Command(names, name =>
		{
			if (!_runs.TryGetValue(name, out var run)) return Outcome.NotFound;

			accepted.Add((run, Erasing(run)));
			Delete(run);
			return Outcome.Accepted;
		});

		try
		{
			foreach (var (run, _) in accepted) await store.DeleteAsync(run.Workflow.Name).ConfigureAwait(false);
		}
		finally
		{
			// All of them, also after a failure: a run that is never told so would keep the daemon from stopping.
			foreach (var (_, erased) in accepted) erased.TrySetResult();
		}

		foreach (var (run, _) in accepted) await run.Gone.Task.ConfigureAwait(false);

		return outcomes;
	}

	/// <summary>Deletes ended jobs; they are gone from the store when the task completes.</summary>
	public async Task<IReadOnlyList<Outcome>> DeleteJobsAsync(IReadOnlyList<JobRef> jobs)
	{
		var marked = new List<(LiveRun Run, string Job)>();
		var outcomes = new List<Outcome>();
		var emptied = new List<(string Run, TaskCompletionSource Erased)>();
		var rows = new List<(string Run, List<string> Jobs, TaskCompletionSource Erased)>();
		lock (_lock)
		{
			outcomes.AddRange(jobs.Select(job => DeleteJob(job, marked)));
			foreach (var group in marked.GroupBy(item => item.Run, item => item.Job))
				if (group.Key.Workflow.Jobs.All(job => job.Deleting))
					emptied.Add((group.Key.Workflow.Name, Erasing(group.Key)));
				else
					rows.Add((group.Key.Workflow.Name, [.. group], Erasing(group.Key)));
			Dispatch();
		}

		try
		{
			foreach (var (run, _) in emptied) await store.DeleteAsync(run).ConfigureAwait(false);
			foreach (var (run, names, _) in rows) await store.DeleteJobsAsync(run, names).ConfigureAwait(false);
		}
		finally
		{
			foreach (var (_, erased) in emptied) erased.TrySetResult();
			foreach (var (_, _, erased) in rows) erased.TrySetResult();
		}

		return outcomes;
	}

	// Called under the lock, before the run can be removed.
	private static TaskCompletionSource Erasing(LiveRun run)
	{
		var erased = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		run.Erasing.Add(erased.Task);
		return erased;
	}

	/// <summary>Moves runs together to just before another one; <see langword="null" /> for the end.</summary>
	public Outcome Reorder(IReadOnlyList<string> names, string? before)
	{
		lock (_lock)
		{
			var runs = _runs.Values.OrderBy(run => run.Workflow.Order ?? long.MaxValue).ToList();
			var outcome = Queue.Move(runs, run => run.Workflow.Name, names, before,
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
	public Outcome ReorderJobs(string workflow, IReadOnlyList<string> names, string? before)
	{
		lock (_lock)
		{
			if (!_runs.TryGetValue(workflow, out var run)) return Outcome.NotFound;

			var outcome = run.Workflow.Move(names, before);
			if (outcome != Outcome.Accepted) return outcome;

			foreach (var job in run.Workflow.Jobs)
			{
				job.Published = job.ToView();
				store.Save(Record(run, job));
			}

			var queued = run.Workflow.Jobs.Where(job => job.Status.IsQueued).ToList();
			events.Publish(new JobsReordered(run.Workflow.Name, [.. queued.Select(job => job.Name)]));
			// A client numbers the list by position. Jobs that left the queue keep their numbers, so where one stands
			// before a job, the job's own row tells the right one.
			for (var i = 0; i < queued.Count; i++)
				if (queued[i].Published is { } view && view.Order != i + 1)
					events.Publish(new JobChanged(run.Workflow.Name, view));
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
	/// <returns><see langword="true" /> when every stored run could be read.</returns>
	public async Task<bool> RecoverAsync(CancellationToken ct)
	{
		var all = true;
		var stored = await store.LoadAllAsync(_ => all = false).ConfigureAwait(false);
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
				logger.LogWarning("Workflow {Name} has the unknown kind {Kind} and was skipped.", record.Name, record.Kind);
				all = false;
				continue;
			}

			try
			{
				var workflow = factory.Restore(record);
				Restore(workflow, record, jobs);
				if (workflow.Jobs.Count == 0)
				{
					await store.DeleteAsync(record.Name).ConfigureAwait(false);
					continue;
				}

				var run = Prepare(workflow);
				foreach (var job in workflow.Jobs) await RecoverAsync(job).ConfigureAwait(false);
				lock (_lock)
				{
					if (!_taken.Add(Naming.FolderName(workflow.Name)))
					{
						logger.LogWarning("Workflow {Name} has the folder of another one and was skipped.", record.Name);
						all = false;
						continue;
					}

					_runs.Add(workflow.Name, run);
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
				logger.LogError(ex, "Workflow {Name} of kind {Kind} could not be restored and was skipped.", record.Name,
					record.Kind);
				all = false;
			}
		}

		logger.LogInformation("Recovered {Count} workflows.", recovered);
		return all;
	}

	private async Task RecoverAsync(Job job)
	{
		try
		{
			// A cancelled job never goes on, so what it could not drop when it was stopped goes now.
			await (job.Status == Status.Cancelled ? job.DiscardAsync() : job.RecoverAsync()).ConfigureAwait(false);
		}
		catch (Exception ex)
		{
			logger.LogWarning(ex, "What job {Job} of workflow {Name} left half done could not be put right.", job.Name,
				job.Workflow.Name);
		}
	}

	/// <summary>
	///     Removes the download folders, working folders and logs of no known run, best-effort. Only for start-up, after
	///     every stored run was read and before a new one can be started.
	/// </summary>
	public void DeleteOrphans()
	{
		foreach (var root in (string[])[workspace.CacheRoot, workspace.WorkingRoot])
			Clean(root, files.GetDirectories, Path.GetFileName, folder => files.DeleteDirectory(folder, true));
		Clean(workspace.RunLogFolder, files.GetFiles, Path.GetFileNameWithoutExtension, files.DeleteFile);
	}

	private void Clean(string root, Func<string, string[]> list, Func<string, string?> nameOf, Action<string> delete)
	{
		TryClean(root, () =>
		{
			if (!files.DirectoryExists(root)) return;
			foreach (var path in list(root))
			{
				lock (_lock)
				{
					if (_taken.Contains(nameOf(path)!)) continue;
				}

				TryClean(path, () => delete(path));
			}
		});
	}

	private void TryClean(string path, Action clean)
	{
		try
		{
			clean();
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			logger.LogWarning(ex, "{Path} could not be cleaned.", path.ReplaceLineEndings(" "));
		}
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

	internal async Task SaveAsync<TState>(Job<TState> job, TState state, int warnings, bool isTold = true)
		where TState : struct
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
		if (!isTold) return;

		lock (_lock)
		{
			job.Reset();
			Publish(run, job);
			Touch(run);
		}
	}

	// The job object of a deleted run is never at work again, so nothing it says late reaches a namesake.
	internal void Announce(Job job, Event @event)
	{
		lock (job.Announcing)
		{
			if (job.Execution is not null) events.Publish(@event);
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

	private Outcome EachJob(string id, Func<LiveRun, Job, bool, Outcome> command, LogContent told)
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
		       run.Workflow.Jobs.FirstOrDefault(job => Naming.Names.Equals(job.Name, id.Job)) is { } found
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

	private Outcome DeleteJob(JobRef id, List<(LiveRun, string)> marked)
	{
		if (Find(id) is not var (run, job)) return Outcome.NotFound;
		if (run.Deleting || job.Deleting) return Outcome.Accepted;
		if (!job.Status.CanDelete) return Outcome.NotAllowed;

		job.Deleting = true;
		marked.Add((run, job.Name));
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

	// Called, under the lock, after every change.
	private void Dispatch()
	{
		if (!_closed) GivePlaces();

		foreach (var run in _runs.Values)
			if (run.Active == 0 && run.Idle.IsCompleted)
				run.File.Close();
	}

	// Gives the places to the first jobs of the queue.
	private void GivePlaces()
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
			if (!run.Deleting)
				TellWaiting(job);
	}

	private static void TellWaiting(Job job)
	{
		if (job is not { Status: Status.Pending, Execution: null, Waiting: false, Deleting: false }) return;
		job.Waiting = true;
		job.Log.Write(LogLevel.Information, new JobWaiting());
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

		var (problem, error, interrupted) = await RunJobAsync(job, execution).ConfigureAwait(false);
		var discarded = false;
		while (true)
		{
			lock (_lock)
			{
				// A stop or a delete may arrive while the job ends, so this is asked again after dropping the work.
				var drop = execution.Interruption >= Interruption.Stop && (interrupted || problem is not null);
				if (discarded || !drop)
				{
					End(run, job, execution, StatusAfter(execution, problem, interrupted), problem, error);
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

	private static async Task<(Problem? Problem, Exception? Error, bool Interrupted)> RunJobAsync(Job job,
		Execution execution)
	{
		if (!execution.HoldsPlace) return (null, null, true);
		try
		{
			execution.Token.ThrowIfCancellationRequested();
			return (await job.RunAsync(execution.Token).ConfigureAwait(false), null, false);
		}
		catch (OperationCanceledException) when (execution.Token.IsCancellationRequested)
		{
			return (null, null, true);
		}
		catch (ProblemException ex)
		{
			return (ex.Problem, ex, false);
		}
		catch (Exception ex)
		{
			return (new UnexpectedProblem(ex.Message), ex, false);
		}
	}

	private static Status StatusAfter(Execution execution, Problem? problem, bool interrupted)
	{
		if (!interrupted && problem is null) return Status.Complete;
		if (execution.Interruption >= Interruption.Stop) return Status.Cancelled;
		if (problem is not null) return Status.Failed;
		return execution.Interruption == Interruption.Yield ? Status.Pending : Status.Paused;
	}

	// The execution, its place and the visible status go in one step; only then does anything hear of it.
	private void End(LiveRun run, Job job, Execution execution, Status status, Problem? problem, Exception? error)
	{
		lock (job.Announcing)
		{
			job.Execution = null;
		}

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
		// Read here, under the lock: a clean-up that began before the deletion must not erase the run. The one of the
		// deletion comes after it and would erase a new run that took the name in between.
		var removed = run.Removed;
		run.Idle = Task.Run(() => IdleAsync(run, previous, over, removed));
	}

	private async Task IdleAsync(LiveRun run, Task previous, bool over, bool removed)
	{
		await previous.ConfigureAwait(false);
		try
		{
			await run.Workflow.OnIdleAsync(over).ConfigureAwait(false);
			if (removed)
			{
				Task[] erasing;
				lock (_lock)
				{
					erasing = [.. run.Erasing];
				}

				await Task.WhenAll(erasing).ConfigureAwait(false);
				run.File.Drop();
				files.DeleteFile(LogPath(run.Workflow.Name));
				// Once more: a write may have been queued since the run was deleted.
				await store.DeleteAsync(run.Workflow.Name).ConfigureAwait(false);
				lock (_lock)
				{
					_taken.Remove(Naming.FolderName(run.Workflow.Name));
				}
			}
		}
		catch (Exception ex)
		{
			// The name of a removed run stays taken: something of it is still there.
			logger.LogWarning(ex, "Workflow {Name} could not be cleaned up.", run.Workflow.Name);
		}

		if (removed) run.Gone.TrySetResult();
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
		events.Publish(new JobChanged(run.Workflow.Name, view));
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
		events.Publish(new JobDeleted(run.Workflow.Name, job.Name));
		if (run.Workflow.Jobs.Count > 0) Touch(run);
		else if (run.Active == 0) Remove(run);
	}

	private void Remove(LiveRun run)
	{
		if (!_runs.Remove(run.Workflow.Name)) return;

		run.Removed = true;
		events.Publish(new WorkflowDeleted(run.Workflow.Name));
		GoIdle(run, true);
	}

	private void PublishQueue()
	{
		events.Publish(new WorkflowsReordered(
		[
			.. _runs.Values.Where(run => run.Workflow.Order is not null)
				.OrderBy(run => run.Workflow.Order)
				.Select(run => run.Workflow.Name)
		]));
	}

	#endregion

	#region Mapping

	private LiveRun Prepare(Workflow workflow)
	{
		var name = workflow.Name;
		var file = new RunFile(
			() => logs.Open(LogPath(name), name, line => events.Publish(new WorkflowLogWritten(name, line))),
			ex => logger.LogWarning(ex, "The log of workflow {Name} cannot be opened.", name));
		var run = new LiveRun(workflow, file);
		workflow.Runtime = this;
		workflow.RunLog = run.Log;
		foreach (var job in workflow.Jobs) job.Run = run;
		return run;
	}

	private string LogPath(string name)
	{
		return WorkflowLog.PathOf(workspace.RunLogFolder, name);
	}

	private void Restore(Workflow workflow, WorkflowRecord record, IReadOnlyList<JobRecord> jobs)
	{
		var rows = jobs.ToDictionary(row => row.Name, Naming.Names);
		foreach (var job in workflow.Jobs)
		{
			// The input still names a job that was deleted.
			if (!rows.TryGetValue(job.Name, out var row))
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
		return new WorkflowRecord(workflow.Name, workflow.Kind,
			run.Input ??= codec.Write(workflow.Input, workflow.Input.GetType()), workflow.Order, workflow.Attempt,
			workflow.Created, workflow.Finished);
	}

	private JobRecord Record(LiveRun run, Job job)
	{
		return new JobRecord(run.Workflow.Name, job.Name, job.Kind, job.Status, job.Model.Order, job.Attempt, job.Warnings,
			job.Finished, job.Error is null ? null : codec.Write(job.Error), job.WriteState(codec), clock.GetUtcNow());
	}

	// The run without its jobs.
	private static WorkflowView Row(LiveRun run)
	{
		var workflow = run.Workflow;
		return new WorkflowView(workflow.Name, workflow.Kind, workflow.Status, workflow.Order,
			workflow.Created, workflow.Finished, workflow.Attempt, workflow.Jobs.Sum(job => job.ShownWarnings), []);
	}

	private static WorkflowView View(LiveRun run)
	{
		return Row(run) with { Jobs = [.. run.Workflow.Jobs.Select(job => job.ToView())] };
	}

	#endregion
}
