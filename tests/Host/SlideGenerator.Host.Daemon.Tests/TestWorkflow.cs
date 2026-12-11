/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Host.Daemon.Tests
 * File: TestWorkflow.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Domain.Workflows.Jobs;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SlideGenerator.Application.Workflows.Models;
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Host.Daemon.Tests;

/// <summary>The saved state of a <see cref="GatedJob" />.</summary>
/// <param name="Value">A number the job saved.</param>
public readonly record struct Counter(int Value);

/// <summary>A job that saves one step, then waits until its gate opens or it is cancelled.</summary>
public sealed class GatedJob : LoggedJob<Counter>
{
	/// <summary>Completes once the job reached the gate.</summary>
	public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

	/// <summary>Opening it lets the job finish.</summary>
	public TaskCompletionSource Gate { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

	/// <summary>Whether the job was cancelled while waiting.</summary>
	public bool Cancelled { get; private set; }

	/// <inheritdoc />
	public override string Kind => "test.job";

	/// <inheritdoc />
	protected override JobProgress Describe(Counter state)
	{
		return new JobProgress("Gated", state.Value, 2, null);
	}

	/// <inheritdoc />
	protected override async Task RunAsync(LoggedRun run, CancellationToken ct)
	{
		await SaveAsync(new Counter(1));
		Started.TrySetResult();
		try
		{
			await Gate.Task.WaitAsync(ct);
		}
		catch (OperationCanceledException)
		{
			Cancelled = true;
			throw;
		}

		await SaveAsync(new Counter(2));
	}
}

/// <summary>A workflow of one <see cref="GatedJob" />, the only kind the test daemon knows.</summary>
public sealed class GatedWorkflow : Workflow
{
	/// <summary>Creates a workflow with a new id.</summary>
	public GatedWorkflow(WorkflowId id) : base(id, "gated")
	{
		Job = Add(new GatedJob());
	}

	/// <summary>The only job.</summary>
	public GatedJob Job { get; }

	/// <inheritdoc />
	public override string Kind => "test";

	/// <inheritdoc />
	public override object Input => new object();
}

/// <summary>Registers <see cref="GatedWorkflow" /> as the kind <c>test</c>.</summary>
public sealed class GatedFactory : IWorkflowFactory
{
	/// <inheritdoc />
	public string Kind => "test";

	/// <inheritdoc />
	public Workflow Restore(WorkflowRecord record)
	{
		return new GatedWorkflow(record.Id);
	}
}

/// <summary>A state codec on plain System.Text.Json.</summary>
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
