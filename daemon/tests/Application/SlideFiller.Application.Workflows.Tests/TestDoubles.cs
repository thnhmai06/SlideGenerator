/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Workflows.Tests
 * File: TestDoubles.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SlideFiller.Application.Logging.Models;
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Application.Storage.Ports;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Application.Workflows.Services;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Domain.Workflows.Workflows;
using SlideFiller.Shared;

namespace SlideFiller.Application.Workflows.Tests;

internal readonly record struct Step(int Done);

internal sealed record TestInput(string[] Names);

/// <summary>A job that does what the test tells it, when the test tells it.</summary>
internal sealed class FakeJob(string name, TestWorkflow owner) : Services.Job<Step>(name, "test.job",
	state => new JobProgress(state.Done, 10))
{
	private readonly SemaphoreSlim _starts = new(0);
	private TaskCompletionSource<Problem?> _finish = Unfinished();
	private CancellationToken _token;

	/// <summary>Ignores its token: the test decides how and when it ends.</summary>
	public bool Slow { get; set; }

	public bool Running { get; private set; }

	/// <summary>It runs, and the host has compared the number of running jobs with the places.</summary>
	public bool Counted { get; set; }

	public int Runs { get; private set; }

	public int Discards { get; private set; }

	public TaskCompletionSource? DiscardGate { get; set; }

	public bool Cancelled => _token.IsCancellationRequested;

	public Step Saved => State;

	/// <summary>Tells something about the job, as a job does while it runs.</summary>
	public void Tell(Event @event)
	{
		Announce(@event);
	}

	public override async Task<Problem?> RunAsync(CancellationToken ct)
	{
		var finish = _finish;
		_token = ct;
		Runs++;
		Running = true;
		owner.Entered(this);
		// Decided when the cancellation arrives, so a test can turn a running job slow.
		var registration = ct.Register(() =>
		{
			if (!Slow) finish.TrySetCanceled(ct);
		});
		_starts.Release();
		try
		{
			return await finish.Task;
		}
		finally
		{
			await registration.DisposeAsync();
			_finish = Unfinished();
			Counted = false;
			Running = false;
		}
	}

	// Ready before the run starts, so a test may end a job that is about to enter.
	private static TaskCompletionSource<Problem?> Unfinished()
	{
		return new TaskCompletionSource<Problem?>(TaskCreationOptions.RunContinuationsAsynchronously);
	}

	public override async Task DiscardAsync()
	{
		Discards++;
		if (DiscardGate is { } gate) await gate.Task;
	}

	public Task Started()
	{
		return _starts.WaitAsync(TimeSpan.FromSeconds(10));
	}

	public void Complete()
	{
		_finish.TrySetResult(null);
	}

	public void Fail(Problem problem)
	{
		_finish.TrySetResult(problem);
	}

	public void Throw(Exception exception)
	{
		_finish.TrySetException(exception);
	}

	/// <summary>Lets a slow job that was cancelled end.</summary>
	public void Unwind()
	{
		_finish.TrySetException(new OperationCanceledException(_token));
	}

	public Task Save(int done, int warnings = 0)
	{
		return SaveAsync(new Step(done), warnings);
	}

	public void Report(int done, int warnings = 0)
	{
		Show(new Step(done), warnings);
	}
}

internal sealed class TestWorkflow : Services.Workflow
{
	public const string KindName = "test";

	public TestWorkflow(string name, TestInput input, Action<FakeJob>? entered = null)
		: base(name, KindName, input)
	{
		OnEntered = entered;
		foreach (var job in input.Names) Add(new FakeJob(job, this));
	}

	private Action<FakeJob>? OnEntered { get; }

	public ConcurrentQueue<bool> Idles { get; } = new();

	public TaskCompletionSource? IdleGate { get; set; }

	public FakeJob this[string name] => Jobs.Cast<FakeJob>().Single(job => job.Name == name);

	public void Entered(FakeJob job)
	{
		OnEntered?.Invoke(job);
	}

	public override async ValueTask OnIdleAsync(bool over)
	{
		Idles.Enqueue(over);
		if (IdleGate is { } gate) await gate.Task;
	}
}

internal sealed class MemoryStore : IWorkflowStore
{
	private readonly Lock _lock = new();
	public Dictionary<string, WorkflowRecord> Runs { get; } = new(Naming.Names);
	public Dictionary<(string Run, string Job), JobRecord> Jobs { get; } = [];
	public Exception? SaveFailure { get; set; }
	public Exception? AddFailure { get; set; }

	/// <summary>Holds back the deletions of whole runs until it is completed.</summary>
	public TaskCompletionSource? DeleteGate { get; set; }

	public Task AddAsync(WorkflowRecord workflow, IReadOnlyList<JobRecord> jobs)
	{
		if (AddFailure is { } failure) return Task.FromException(failure);
		lock (_lock)
		{
			Forget(workflow.Name);
			Runs.Add(workflow.Name, workflow);
			foreach (var job in jobs) Jobs.Add((job.Workflow, job.Name), job);
		}

		return Task.CompletedTask;
	}

	public void Save(WorkflowRecord workflow)
	{
		lock (_lock)
		{
			if (Runs.ContainsKey(workflow.Name)) Runs[workflow.Name] = workflow;
		}
	}

	public void Save(JobRecord job)
	{
		lock (_lock)
		{
			if (Jobs.ContainsKey((job.Workflow, job.Name))) Jobs[(job.Workflow, job.Name)] = job;
		}
	}

	public Task SaveNowAsync(JobRecord job)
	{
		if (SaveFailure is { } failure) return Task.FromException(failure);
		Save(job);
		return Task.CompletedTask;
	}

	public async Task DeleteAsync(string workflow)
	{
		if (DeleteGate is { } gate) await gate.Task;
		lock (_lock)
		{
			Forget(workflow);
		}
	}

	public Task DeleteJobsAsync(string workflow, IReadOnlyList<string> jobs)
	{
		lock (_lock)
		{
			foreach (var job in jobs) Jobs.Remove((workflow, job));
		}

		return Task.CompletedTask;
	}

	public Task<IReadOnlyList<(WorkflowRecord Workflow, IReadOnlyList<JobRecord> Jobs)>> LoadAllAsync(Action<string>? unreadable = null)
	{
		lock (_lock)
		{
			return Task.FromResult<IReadOnlyList<(WorkflowRecord, IReadOnlyList<JobRecord>)>>(
			[
				.. Runs.Values.Select(run =>
					(run, (IReadOnlyList<JobRecord>)[.. Jobs.Values.Where(j => j.Workflow == run.Name)]))
			]);
		}
	}

	public Task FlushAsync()
	{
		return Task.CompletedTask;
	}

	private void Forget(string workflow)
	{
		Runs.Remove(workflow);
		foreach (var key in Jobs.Keys.Where(key => Naming.Names.Equals(key.Run, workflow)).ToList()) Jobs.Remove(key);
	}
}

internal sealed class TestCodec : IStateCodec
{
	public string Write<T>(T value)
	{
		return value is Problem problem ? problem.Message : JsonSerializer.Serialize(value);
	}

	public T Read<T>(string json)
	{
		return typeof(T) == typeof(Problem)
			? (T)(object)new UnexpectedProblem(json)
			: JsonSerializer.Deserialize<T>(json)!;
	}

	public string Write(object value, Type type)
	{
		return JsonSerializer.Serialize(value, type);
	}

	public object Read(Type type, string json)
	{
		return JsonSerializer.Deserialize(json, type)!;
	}
}

internal sealed class RecordingEvents : IEventPublisher
{
	private readonly List<Event> _all = [];
	private TaskCompletionSource _next = new(TaskCreationOptions.RunContinuationsAsynchronously);

	public IReadOnlyList<Event> All
	{
		get
		{
			lock (_all)
			{
				return [.. _all];
			}
		}
	}

	/// <summary>Runs on the publishing thread, while the event goes out.</summary>
	public Action<Event>? Published { get; set; }

	public void Publish(Event @event)
	{
		Published?.Invoke(@event);
		lock (_all)
		{
			_all.Add(@event);
			_next.TrySetResult();
			_next = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		}
	}

	public void Clear()
	{
		lock (_all)
		{
			_all.Clear();
		}
	}

	/// <summary>Has every waiting <see cref="Until" /> look again, for a change that publishes no event.</summary>
	public void Wake()
	{
		lock (_all)
		{
			_next.TrySetResult();
			_next = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		}
	}

	public async Task Until(Func<bool> condition)
	{
		while (true)
		{
			Task next;
			lock (_all)
			{
				next = _next.Task;
			}

			if (condition()) return;
			await next.WaitAsync(TimeSpan.FromSeconds(10));
		}
	}
}

internal sealed class FakeLogs : IRunLogFactory
{
	public List<string> Lines { get; } = [];
	public bool Broken { get; set; }
	public int Open_ { get; private set; }

	public IRunLog Open(string path, string? run, Action<LogLine> written)
	{
		if (Broken) throw new UnauthorizedAccessException("no log");
		lock (Lines)
		{
			Open_++;
		}

		return new Log(this, "");
	}

	private sealed class Log(FakeLogs owner, string at) : IRunLog
	{
		public ILog At(string level, object id, int? attempt = null)
		{
			return new Log(owner, $"{at}{level} {id}#{attempt} ");
		}

		public void Write(LogLevel level, LogContent content)
		{
			Add(level, content.GetType().Name);
		}

		public void Write(LogLevel level, Problem problem, Exception? error = null)
		{
			Add(level, problem.Message);
		}

		public void Write(LogLevel level, string message, Exception? error = null)
		{
			Add(level, message);
		}

		public void Dispose()
		{
			lock (owner.Lines)
			{
				owner.Open_--;
			}
		}

		private void Add(LogLevel level, string text)
		{
			lock (owner.Lines)
			{
				owner.Lines.Add($"{at}{level} {text}");
			}
		}
	}
}

/// <summary>A runtime over doubles.</summary>
internal sealed class Host
{
	public Host(int places = 2, MemoryStore? store = null)
	{
		Places = places;
		Store = store ?? new MemoryStore();
		var workspace = Substitute.For<IWorkspace>();
		workspace.RunLogFolder.Returns(Path.GetTempPath());
		workspace.CacheRoot.Returns("cache");
		workspace.WorkingRoot.Returns("working");
		var factory = Substitute.For<IWorkflowFactory>();
		factory.Kind.Returns(TestWorkflow.KindName);
		factory.Restore(Arg.Any<WorkflowRecord>()).Returns(call =>
		{
			var record = call.Arg<WorkflowRecord>();
			return new TestWorkflow(record.Name, Codec.Read<TestInput>(record.Input), Entered);
		});
		Files = Substitute.For<IFileStore>();
		Runtime = new Runtime(Store, Codec, Events, Logs, workspace, Files, () => Places, TimeProvider.System,
			[factory], NullLogger<Runtime>.Instance);
	}

	public Runtime Runtime { get; }
	public MemoryStore Store { get; }
	public TestCodec Codec { get; } = new();
	public RecordingEvents Events { get; } = new();
	public FakeLogs Logs { get; } = new();
	public IFileStore Files { get; }
	public int Places { get; set; }

	/// <summary>Starts at which more jobs were running than there are places.</summary>
	public ConcurrentQueue<string> Overruns { get; } = new();

	private ConcurrentBag<TestWorkflow> Started { get; } = [];

	private int _started;

	private void Entered(FakeJob job)
	{
		var running = Started.SelectMany(run => run.Jobs.Cast<FakeJob>()).Count(j => j.Running);
		if (running > Places) Overruns.Enqueue($"{running} running with {Places} places");
		job.Counted = true;
		Events.Wake();
	}

	public async Task<TestWorkflow> Start(params string[] names)
	{
		return await StartAs($"run{Interlocked.Increment(ref _started)}", names);
	}

	public async Task<TestWorkflow> StartAs(string name, params string[] jobs)
	{
		var run = new TestWorkflow(name, new TestInput(jobs), Entered);
		Started.Add(run);
		await Runtime.StartAsync(run);
		return run;
	}

	public Task Until(Func<bool> condition)
	{
		return Events.Until(condition);
	}

	public Task Becomes(FakeJob job, Status status)
	{
		return Events.Until(() => job.Status == status);
	}

	public JobRef Ref(TestWorkflow run, string name)
	{
		return new JobRef(run.Name, run[name].Name);
	}

	public Outcome Pause(TestWorkflow run, string name)
	{
		return Runtime.PauseJobs([Ref(run, name)])[0];
	}

	public Outcome Resume(TestWorkflow run, string name)
	{
		return Runtime.ResumeJobs([Ref(run, name)])[0];
	}

	public Outcome Stop(TestWorkflow run, string name)
	{
		return Runtime.StopJobs([Ref(run, name)])[0];
	}

	public async Task<Outcome> Delete(TestWorkflow run, string name)
	{
		return (await Runtime.DeleteJobsAsync([Ref(run, name)]))[0];
	}

	/// <summary>The statuses of the jobs of a run, one letter each: P, R, S (paused), C, F, X (cancelled).</summary>
	public static string Letters(TestWorkflow run)
	{
		return string.Concat(run.Jobs.Cast<FakeJob>().Select(job => job.Status switch
		{
			Status.Pending => "P",
			Status.Running => "R",
			Status.Paused => "S",
			Status.Complete => "C",
			Status.Failed => "F",
			_ => "X"
		}));
	}
}
