/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: WorkflowObserver.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.Logging;
using SlideGenerator.Application.Workflows.Models;
using SlideGenerator.Application.Workflows.Persistence;
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Domain.Workflows;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Application.Workflows.Services;

/// <summary>
///     Maps <see cref="IWorkflowEngine{TKey,TState}" />'s generic lifecycle callbacks onto
///     <see cref="IWorkflowsRepository" />/<see cref="IEventBus" /> — the only place a workflow's own
///     <see cref="JobStatus" /> is assigned. (Job statuses are assigned by <see cref="JobsWorkflow" />.)
///     The persist and publish side effects below are not atomic with each other; that is an accepted
///     application-level integration detail, not a guarantee <c>SlideGenerator.Workflows</c> makes.
/// </summary>
internal sealed class WorkflowObserver(
	IWorkflowsRepository workflowsRepository,
	IEventBus eventBus,
	ILogger<WorkflowObserver> logger) : IWorkflowObserver<string, WorkflowSnapshot>
{
	/// <inheritdoc />
	public Task OnProgressAsync(string key, WorkflowSnapshot state, bool durable, CancellationToken ct)
	{
		return PersistAndPublishAsync(state with { Status = WorkflowStatus.Running, Timestamp = DateTimeOffset.UtcNow },
			ct);
	}

	/// <inheritdoc />
	public Task OnPausedAsync(string key, WorkflowSnapshot state, CancellationToken ct)
	{
		return PersistAndPublishAsync(state with { Status = WorkflowStatus.Paused, Timestamp = DateTimeOffset.UtcNow },
			ct);
	}

	/// <inheritdoc />
	public Task OnResumedAsync(string key, WorkflowSnapshot state, CancellationToken ct)
	{
		return PersistAndPublishAsync(state with { Status = WorkflowStatus.Running, Timestamp = DateTimeOffset.UtcNow },
			ct);
	}

	/// <inheritdoc />
	public Task OnTerminalAsync(string key, WorkflowTerminalResult<WorkflowSnapshot> result, CancellationToken ct)
	{
		var status = result.Outcome switch
		{
			WorkflowOutcome.Completed => WorkflowStatus.Complete,
			WorkflowOutcome.Cancelled => WorkflowStatus.Cancelled,
			WorkflowOutcome.Faulted => WorkflowStatus.Error,
			_ => throw new ArgumentOutOfRangeException(nameof(result), result.Outcome, null)
		};
		if (result.Outcome == WorkflowOutcome.Faulted)
			logger.LogError(result.Exception, "Workflow {WorkflowId} failed.", key);

		return PersistAndPublishAsync(
			result.State with { Status = status, Timestamp = DateTimeOffset.UtcNow }, ct);
	}

	private async Task PersistAndPublishAsync(WorkflowSnapshot state, CancellationToken ct)
	{
		await workflowsRepository.UpdateStatusAsync(state.WorkflowId, state.Status, ct).ConfigureAwait(false);
		eventBus.Publish(state);
	}
}