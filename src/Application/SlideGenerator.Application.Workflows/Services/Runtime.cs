/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: Runtime.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Collections.Concurrent;
using SlideGenerator.Application.Workflows.Messages;
using SlideGenerator.Application.Workflows.Models;
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Application.Workflows.Services;

/// <summary>
///     The only registry of live workflows: it starts them, recovers them at startup, deletes them and pauses them
///     all at shutdown.
/// </summary>
/// <param name="context">The dependencies handed to every workflow.</param>
/// <param name="factories">One factory per workflow kind.</param>
public sealed class Runtime(WorkflowContext context, IEnumerable<IWorkflowFactory> factories)
{
	private readonly ConcurrentDictionary<WorkflowId, Workflow> _live = new();
	private readonly Dictionary<string, IWorkflowFactory> _factories = factories.ToDictionary(factory => factory.Kind);

	/// <summary>Every live workflow, finished ones included.</summary>
	public IReadOnlyCollection<Workflow> All => [.. _live.Values];

	/// <summary>Finds a live workflow.</summary>
	/// <param name="id">The workflow id.</param>
	/// <returns>The workflow, or <see langword="null" /> when there is none.</returns>
	public Workflow? Find(WorkflowId id)
	{
		return _live.GetValueOrDefault(id);
	}

	/// <summary>Persists a new workflow with its jobs, then starts running it.</summary>
	/// <param name="workflow">The workflow to start.</param>
	/// <returns>The same workflow, already running.</returns>
	public async Task<Workflow> StartAsync(Workflow workflow)
	{
		workflow.Attach(context);
		if (!_live.TryAdd(workflow.Id, workflow))
			throw new InvalidOperationException($"Workflow {workflow.Id} is already in the runtime.");

		await workflow.AddToStoreAsync().ConfigureAwait(false);
		workflow.Begin();
		return workflow;
	}

	/// <summary>Stops a workflow, waits for its run to unwind, then deletes its rows and its log.</summary>
	/// <param name="id">The workflow id.</param>
	/// <returns><see langword="false" /> when there is no such workflow.</returns>
	public async Task<bool> DeleteAsync(WorkflowId id)
	{
		if (!_live.TryGetValue(id, out var workflow))
			return false;

		await workflow.StopAsync().ConfigureAwait(false);
		await workflow.WaitIdleAsync().ConfigureAwait(false);
		_live.TryRemove(id, out _);
		await context.Store.DeleteAsync(id).ConfigureAwait(false);
		context.DropLog(id);
		context.Events.Publish(new WorkflowDeleted(id));
		return true;
	}

	/// <summary>
	///     Loads every stored workflow. Whatever was pending or running becomes paused; nothing runs until it is
	///     resumed. A workflow of an unknown kind is skipped.
	/// </summary>
	/// <param name="ct">Cancels the load.</param>
	public async Task RecoverAsync(CancellationToken ct)
	{
		foreach (var (record, jobs) in await context.Store.LoadAllAsync().ConfigureAwait(false))
		{
			ct.ThrowIfCancellationRequested();
			if (!_factories.TryGetValue(record.Kind, out var factory))
				continue;

			var workflow = factory.Restore(record);
			workflow.Attach(context);
			await workflow.RestoreAsync(record, jobs).ConfigureAwait(false);
			_live[workflow.Id] = workflow;
			context.Events.Publish(new WorkflowAdded(workflow.ToView()));
		}
	}

	/// <summary>Pauses every running workflow, so the next start resumes them like after a crash, and flushes the store.</summary>
	public async Task ShutdownAsync()
	{
		await Task.WhenAll(_live.Values.Select(workflow => workflow.PauseAsync())).ConfigureAwait(false);
		await context.Store.FlushAsync().ConfigureAwait(false);
	}
}
