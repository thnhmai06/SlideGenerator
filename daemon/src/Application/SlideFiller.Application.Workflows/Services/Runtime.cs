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

using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Application.Workflows.Models;
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Workflows;

namespace SlideFiller.Application.Workflows.Services;

/// <summary>
///     The only registry of live workflows: it starts them, recovers them at startup, deletes them and pauses them
///     all at shutdown.
/// </summary>
/// <param name="context">The dependencies handed to every workflow.</param>
/// <param name="factories">One factory per workflow kind.</param>
/// <param name="logger">Reports the stored workflows that could not be restored.</param>
public sealed class Runtime(WorkflowContext context, IEnumerable<IWorkflowFactory> factories, ILogger<Runtime> logger)
{
	private readonly Dictionary<string, IWorkflowFactory> _factories = factories.ToDictionary(factory => factory.Kind);
	private readonly ConcurrentDictionary<WorkflowId, WorkflowRunner> _live = new();

	/// <summary>Every live workflow, finished ones included.</summary>
	public IReadOnlyCollection<Workflow> All => [.. _live.Values.Select(runner => runner.Workflow)];

	/// <summary>Finds a live workflow.</summary>
	/// <param name="id">The workflow id.</param>
	/// <returns>The workflow, or <see langword="null" /> when there is none.</returns>
	public Workflow? Find(WorkflowId id)
	{
		return _live.GetValueOrDefault(id)?.Workflow;
	}

	/// <summary>Takes a snapshot of the live workflows that match a filter.</summary>
	/// <param name="filter">Which workflows to list.</param>
	public IReadOnlyList<WorkflowView> List(WorkflowFilter filter)
	{
		return
		[
			.. All.Where(workflow =>
					filter == WorkflowFilter.All || workflow.IsFinished == (filter == WorkflowFilter.Finished))
				.Select(workflow => workflow.ToView())
		];
	}

	/// <summary>Pauses a workflow.</summary>
	/// <param name="id">The workflow id.</param>
	public Task<ControlOutcome> PauseAsync(WorkflowId id)
	{
		return ControlAsync(id, runner => runner.PauseAsync());
	}

	/// <summary>Resumes a workflow.</summary>
	/// <param name="id">The workflow id.</param>
	public Task<ControlOutcome> ResumeAsync(WorkflowId id)
	{
		return ControlAsync(id, runner => runner.ResumeAsync());
	}

	/// <summary>Stops a workflow.</summary>
	/// <param name="id">The workflow id.</param>
	public Task<ControlOutcome> StopAsync(WorkflowId id)
	{
		return ControlAsync(id, runner => runner.StopAsync());
	}

	/// <summary>Pauses one job of a workflow.</summary>
	/// <param name="id">The workflow id.</param>
	/// <param name="job">The job index.</param>
	public Task<ControlOutcome> PauseJobAsync(WorkflowId id, int job)
	{
		return ControlAsync(id, runner => runner.PauseJobAsync(job));
	}

	/// <summary>Resumes one job of a workflow.</summary>
	/// <param name="id">The workflow id.</param>
	/// <param name="job">The job index.</param>
	public Task<ControlOutcome> ResumeJobAsync(WorkflowId id, int job)
	{
		return ControlAsync(id, runner => runner.ResumeJobAsync(job));
	}

	/// <summary>Stops one job of a workflow.</summary>
	/// <param name="id">The workflow id.</param>
	/// <param name="job">The job index.</param>
	public Task<ControlOutcome> StopJobAsync(WorkflowId id, int job)
	{
		return ControlAsync(id, runner => runner.StopJobAsync(job));
	}

	/// <summary>Pauses every workflow that can be paused.</summary>
	/// <returns>How many paused.</returns>
	public Task<int> PauseAllAsync()
	{
		return CountDoneAsync(runner => runner.PauseAsync());
	}

	/// <summary>Stops every workflow that can be stopped.</summary>
	/// <returns>How many stopped.</returns>
	public Task<int> StopAllAsync()
	{
		return CountDoneAsync(runner => runner.StopAsync());
	}

	/// <summary>Deletes every finished workflow; a failed one is not finished, because it can be resumed.</summary>
	/// <returns>How many were deleted.</returns>
	public async Task<int> DeleteFinishedAsync()
	{
		var deleted = await Task.WhenAll(All.Where(workflow => workflow.IsFinished)
			.Select(workflow => DeleteAsync(workflow.Id))).ConfigureAwait(false);
		return deleted.Count(done => done);
	}

	/// <summary>Persists a new workflow with its jobs, then starts running it.</summary>
	/// <param name="workflow">The workflow to start.</param>
	/// <returns>The same workflow, already running.</returns>
	public async Task<Workflow> StartAsync(Workflow workflow)
	{
		var runner = new WorkflowRunner(workflow, context);
		if (!_live.TryAdd(workflow.Id, runner))
			throw new InvalidOperationException($"Workflow {workflow.Id} is already in the runtime.");

		try
		{
			await runner.AddToStoreAsync().ConfigureAwait(false);
		}
		catch
		{
			_live.TryRemove(workflow.Id, out _);
			throw;
		}

		runner.Begin();
		return workflow;
	}

	/// <summary>Stops a workflow, waits for its run to unwind, then deletes its rows and its log.</summary>
	/// <param name="id">The workflow id.</param>
	/// <returns><see langword="false" /> when there is no such workflow.</returns>
	public async Task<bool> DeleteAsync(WorkflowId id)
	{
		if (!_live.TryGetValue(id, out var runner))
			return false;

		await runner.StopAsync().ConfigureAwait(false);
		await runner.WaitIdleAsync().ConfigureAwait(false);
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
		var recovered = 0;
		foreach (var (record, jobs) in await context.Store.LoadAllAsync().ConfigureAwait(false))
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
				var runner = new WorkflowRunner(workflow, context);
				await runner.RestoreAsync(record, jobs).ConfigureAwait(false);
				_live[workflow.Id] = runner;
				context.Events.Publish(new WorkflowAdded(workflow.ToView()));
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

	/// <summary>Pauses every running workflow, so the next start resumes them like after a crash, and flushes the store.</summary>
	public async Task ShutdownAsync()
	{
		await Task.WhenAll(_live.Values.Select(async runner =>
		{
			await runner.PauseAsync().ConfigureAwait(false);
			await runner.WaitIdleAsync().ConfigureAwait(false);
		})).ConfigureAwait(false);
		await context.Store.FlushAsync().ConfigureAwait(false);
	}

	private async Task<ControlOutcome> ControlAsync(WorkflowId id, Func<WorkflowRunner, Task<ControlOutcome>> action)
	{
		return _live.GetValueOrDefault(id) is { } runner
			? await action(runner).ConfigureAwait(false)
			: ControlOutcome.NotFound;
	}

	private async Task<int> CountDoneAsync(Func<WorkflowRunner, Task<ControlOutcome>> action)
	{
		var results = await Task.WhenAll(_live.Values.Select(action)).ConfigureAwait(false);
		return results.Count(result => result == ControlOutcome.Done);
	}
}