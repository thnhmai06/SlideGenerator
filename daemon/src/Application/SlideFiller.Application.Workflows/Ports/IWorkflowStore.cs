/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Workflows
 * File: IWorkflowStore.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Domain.Workflows.Workflows;

namespace SlideFiller.Application.Workflows.Ports;

/// <summary>
///     Keeps runs and their jobs. Only <see cref="AddAsync" /> creates a row: a save for a deleted row does nothing.
///     Saves of one row take effect in the order of the calls, and no call does its writing before it returns.
/// </summary>
public interface IWorkflowStore
{
	/// <summary>Adds a run with its jobs; they are stored when the task completes.</summary>
	Task AddAsync(WorkflowRecord workflow, IReadOnlyList<JobRecord> jobs);

	/// <summary>Takes a change of a run, to be stored soon.</summary>
	void Save(WorkflowRecord workflow);

	/// <summary>Takes a change of a job, to be stored soon.</summary>
	void Save(JobRecord job);

	/// <summary>Takes a change of a job; it is stored when the task completes.</summary>
	Task SaveNowAsync(JobRecord job);

	/// <summary>Deletes a run with its jobs.</summary>
	Task DeleteAsync(string workflow);

	/// <summary>Deletes jobs of a run.</summary>
	Task DeleteJobsAsync(string workflow, IReadOnlyList<string> jobs);

	/// <summary>Gets everything that is stored and can be read.</summary>
	/// <param name="unreadable">Told the name of each run that was left out because a row of it cannot be read.</param>
	Task<IReadOnlyList<(WorkflowRecord Workflow, IReadOnlyList<JobRecord> Jobs)>> LoadAllAsync(
		Action<string>? unreadable = null);

	/// <summary>Stores every change taken so far.</summary>
	Task FlushAsync();
}
