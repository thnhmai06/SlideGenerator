/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: IWorkflowStore.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Workflows.Models;
using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Application.Workflows.Ports;

/// <summary>Persists workflows and their jobs.</summary>
public interface IWorkflowStore
{
	/// <summary>Stores a new workflow with its jobs; the rows are written before it returns.</summary>
	Task AddAsync(WorkflowRecord workflow, IReadOnlyList<JobRecord> jobs);

	/// <summary>Queues a job write. Writes are coalesced per job and flushed in the background.</summary>
	void Save(JobRecord job);

	/// <summary>Writes a job now.</summary>
	Task SaveNowAsync(JobRecord job);

	/// <summary>Writes a workflow's status and finish time.</summary>
	Task SetStatusAsync(WorkflowId id, WorkflowStatus status, DateTimeOffset? finished);

	/// <summary>Loads every stored workflow with its jobs.</summary>
	Task<IReadOnlyList<(WorkflowRecord Workflow, IReadOnlyList<JobRecord> Jobs)>> LoadAllAsync();

	/// <summary>Deletes a workflow and its jobs.</summary>
	Task DeleteAsync(WorkflowId id);

	/// <summary>Writes every queued job write.</summary>
	Task FlushAsync();
}
