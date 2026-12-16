/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows.Tests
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
using Microsoft.Extensions.Logging.Abstractions;
using SlideGenerator.Application.Workflows.Messages;
using SlideGenerator.Application.Workflows.Models;
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;
using Job = SlideGenerator.Application.Workflows.Services.Job;
using Workflow = SlideGenerator.Application.Workflows.Services.Workflow;

namespace SlideGenerator.Application.Workflows.Tests;

/// <summary>The saved state of a <see cref="TestJob" />.</summary>
/// <param name="Value">A number the job saved.</param>
public readonly record struct Counter(int Value);

/// <summary>A job whose work is a delegate, so each test scripts exactly what it needs.</summary>
/// <param name="name">A label recorded in traces.</param>
/// <param name="body">The work; by default the job completes at once.</param>
public sealed class TestJob(string name, Func<TestJob, LoggedRun, CancellationToken, Task>? body = null)
	: LoggedJob<Counter>("test.job")
{
	/// <summary>Completes when the body calls <see cref="BlockAsync" />.</summary>
	public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

	/// <summary>The <see cref="JobRun.IsRecovery" /> of every run, in order.</summary>
	public ConcurrentQueue<bool> Runs { get; } = new();

	/// <summary>Whether <see cref="Job.DiscardAsync" /> was called.</summary>
	public bool Discarded { get; private set; }

	/// <summary>The label.</summary>
	public string Name => name;

	/// <summary>Saves a state through the protected API.</summary>
	public Task Save(int value, bool durable = false)
	{
		return SaveAsync(new Counter(value), durable);
	}

	/// <summary>Signals <see cref="Started" /> and waits until the run is cancelled.</summary>
	public async Task BlockAsync(CancellationToken ct)
	{
		Started.TrySetResult();
		await Task.Delay(Timeout.Infinite, ct);
	}

	/// <inheritdoc />
	protected override Task RunAsync(LoggedRun run, CancellationToken ct)
	{
		Runs.Enqueue(run.IsRecovery);
		return body?.Invoke(this, run, ct) ?? Task.CompletedTask;
	}

	/// <inheritdoc />
	protected override ValueTask DiscardAsync(LoggedRun run)
	{
		Discarded = true;
		return default;
	}
}

/// <summary>A workflow whose jobs the test adds by hand.</summary>
public sealed class TestWorkflow(WorkflowId id, string name) : Workflow(id, name, "test", new object())
{
	/// <summary>How many times <c>OnFinishedAsync</c> ran.</summary>
	public int FinishedCalls;

	/// <summary>Creates a workflow with a new id.</summary>
	public TestWorkflow(string name) : this(WorkflowId.New(), name)
	{
	}

	/// <summary>Adds a job.</summary>
	public TJob Put<TJob>(TJob job, Job[]? after = null, Func<bool>? when = null) where TJob : Job
	{
		return Add(job, after, when);
	}

	/// <summary>Adds a child workflow.</summary>
	public SubWorkflowJob Nest(Workflow child, Job[]? after = null)
	{
		return Add(new SubWorkflowJob(child), after);
	}

	/// <inheritdoc />
	public override ValueTask OnFinishedAsync()
	{
		Interlocked.Increment(ref FinishedCalls);
		return default;
	}
}

/// <summary>A store that keeps everything in memory and counts flushes.</summary>
public sealed class MemoryStore : IWorkflowStore
{
	private readonly Dictionary<(WorkflowId, int), JobRecord> _jobs = [];
	private readonly Lock _lock = new();
	private readonly Dictionary<WorkflowId, WorkflowRecord> _workflows = [];

	/// <summary>How many times <see cref="FlushAsync" /> ran.</summary>
	public int Flushes { get; private set; }

	/// <summary>When set, <see cref="SaveNowAsync" /> throws for the records it returns <see langword="true" /> for.</summary>
	public Func<JobRecord, bool>? FailSaveNow { get; set; }

	/// <summary>When set, <see cref="SaveNowAsync" /> awaits it before it writes, so a test can hold a write open.</summary>
	public Func<JobRecord, Task>? BeforeSaveNow { get; set; }

	/// <summary>When <see langword="true" />, <see cref="AddAsync" /> throws.</summary>
	public bool FailAdd { get; set; }

	/// <inheritdoc />
	public Task AddAsync(WorkflowRecord workflow, IReadOnlyList<JobRecord> jobs)
	{
		if (FailAdd)
			throw new IOException("The store is unavailable.");

		lock (_lock)
		{
			_workflows[workflow.Id] = workflow;
			foreach (var job in jobs)
				_jobs[(job.WorkflowId, job.Index)] = job;
		}

		return Task.CompletedTask;
	}

	/// <inheritdoc />
	public void Save(JobRecord job)
	{
		lock (_lock)
		{
			_jobs[(job.WorkflowId, job.Index)] = job;
		}
	}

	/// <inheritdoc />
	public async Task SaveNowAsync(JobRecord job)
	{
		if (FailSaveNow?.Invoke(job) == true)
			throw new IOException("The store is unavailable.");

		if (BeforeSaveNow is { } gate)
			await gate(job).ConfigureAwait(false);

		Save(job);
	}

	/// <inheritdoc />
	public Task SetStatusAsync(WorkflowId id, WorkflowStatus status, DateTimeOffset? finished)
	{
		lock (_lock)
		{
			_workflows[id] = _workflows[id] with { Status = status, Finished = finished };
		}

		return Task.CompletedTask;
	}

	/// <inheritdoc />
	public Task<IReadOnlyList<(WorkflowRecord Workflow, IReadOnlyList<JobRecord> Jobs)>> LoadAllAsync()
	{
		lock (_lock)
		{
			return Task.FromResult<IReadOnlyList<(WorkflowRecord, IReadOnlyList<JobRecord>)>>([
				.. _workflows.Values.Select(workflow => (workflow,
					(IReadOnlyList<JobRecord>)[.. _jobs.Values.Where(job => job.WorkflowId == workflow.Id)]))
			]);
		}
	}

	/// <inheritdoc />
	public Task DeleteAsync(WorkflowId id)
	{
		lock (_lock)
		{
			_workflows.Remove(id);
			foreach (var key in _jobs.Keys.Where(key => key.Item1 == id).ToList())
				_jobs.Remove(key);
		}

		return Task.CompletedTask;
	}

	/// <inheritdoc />
	public Task FlushAsync()
	{
		lock (_lock)
		{
			Flushes++;
		}

		return Task.CompletedTask;
	}

	/// <summary>The stored workflow, or <see langword="null" />.</summary>
	public WorkflowRecord? Workflow(WorkflowId id)
	{
		lock (_lock)
		{
			return _workflows.GetValueOrDefault(id);
		}
	}

	/// <summary>The stored job, or <see langword="null" />.</summary>
	public JobRecord? Job(WorkflowId id, int index)
	{
		lock (_lock)
		{
			return _jobs.GetValueOrDefault((id, index));
		}
	}
}

/// <summary>Collects published events.</summary>
public sealed class RecordingEvents : IEventPublisher
{
	/// <summary>Every event, in publish order.</summary>
	public ConcurrentQueue<Event> All { get; } = new();

	/// <inheritdoc />
	public void Publish(Event @event)
	{
		All.Enqueue(@event);
	}
}

/// <summary>A codec on System.Text.Json.</summary>
public sealed class JsonCodec : IStateCodec
{
	/// <inheritdoc />
	public string Write<T>(T value)
	{
		return JsonSerializer.Serialize(value);
	}

	/// <inheritdoc />
	public T Read<T>(string json)
	{
		return JsonSerializer.Deserialize<T>(json)!;
	}

	/// <inheritdoc />
	public string Write(object value, Type type)
	{
		return JsonSerializer.Serialize(value, type);
	}

	/// <inheritdoc />
	public object Read(Type type, string json)
	{
		return JsonSerializer.Deserialize(json, type)!;
	}
}

/// <summary>A factory that rebuilds <see cref="TestWorkflow" />s with the jobs a test supplies.</summary>
public sealed class TestFactory(Action<TestWorkflow> build) : IWorkflowFactory
{
	/// <inheritdoc />
	public string Kind => "test";

	/// <inheritdoc />
	public Workflow Restore(WorkflowRecord record)
	{
		var workflow = new TestWorkflow(record.Id, record.Name);
		build(workflow);
		return workflow;
	}
}

/// <summary>A runtime wired to in-memory fakes.</summary>
public sealed class Rig
{
	/// <summary>Creates the rig.</summary>
	/// <param name="limit">The job gate limit.</param>
	/// <param name="build">What the factory adds to a restored workflow.</param>
	public Rig(int limit = 5, Action<TestWorkflow>? build = null)
	{
		Context = new WorkflowContext(TimeProvider.System, Store, new JsonCodec(), Events, new JobGate(() => limit),
			_ => NullLoggerFactory.Instance, _ => { });
		Runtime = new Runtime(Context, [new TestFactory(build ?? (_ => { }))], NullLogger<Runtime>.Instance);
	}

	/// <summary>The store.</summary>
	public MemoryStore Store { get; } = new();

	/// <summary>The recorded events.</summary>
	public RecordingEvents Events { get; } = new();

	/// <summary>The context handed to workflows.</summary>
	public WorkflowContext Context { get; }

	/// <summary>The runtime under test.</summary>
	public Runtime Runtime { get; }

	/// <summary>Starts a workflow and waits for its run to unwind, failing instead of hanging.</summary>
	public async Task<TestWorkflow> RunAsync(TestWorkflow workflow)
	{
		await Runtime.StartAsync(workflow);
		await workflow.WaitIdleAsync().WaitAsync(TimeSpan.FromSeconds(10));
		return workflow;
	}
}