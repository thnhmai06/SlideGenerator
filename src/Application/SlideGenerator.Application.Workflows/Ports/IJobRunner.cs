/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: IJobRunner.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.Logging;
using SlideGenerator.Domain.Workflows;
using SlideGenerator.Domain.Workflows.Jobs;

namespace SlideGenerator.Application.Workflows.Ports;

/// <summary>
///     What the job layer asks of whoever defines the work: a scope per workflow in which its jobs run. The job layer
///     only schedules, persists and reports; what a job does is entirely up to the runner.
/// </summary>
public interface IJobRunner
{
	/// <summary>Opens the scope for one workflow's jobs. Disposed when the workflow's run unwinds.</summary>
	/// <param name="workflowId">The workflow whose jobs will run in the scope.</param>
	IJobScope BeginWorkflow(string workflowId);

	/// <summary>Removes what earlier runs left behind for every workflow not in <paramref name="activeWorkflowIds" />.</summary>
	/// <param name="activeWorkflowIds">The workflows that are about to resume.</param>
	void DeleteOrphans(IReadOnlySet<string> activeWorkflowIds);
}

/// <summary>The jobs of one workflow, run by an <see cref="IJobRunner" />. Shared by every job of the workflow.</summary>
public interface IJobScope : IDisposable
{
	/// <summary>Runs one job to completion, or until <paramref name="ct" /> is cancelled.</summary>
	/// <param name="initial">The job as persisted, which says where to continue.</param>
	/// <param name="context">What the job sees of the workflow running it.</param>
	/// <param name="ct">Cancels the job.</param>
	/// <returns>The job's final snapshot.</returns>
	Task<JobSnapshot> RunAsync(JobSnapshot initial, IJobContext context, CancellationToken ct);

	/// <summary>Discards what an unfinished job left behind; a crashed job never gets here and keeps it.</summary>
	/// <param name="job">The job that did not complete.</param>
	/// <param name="logger">Where to log.</param>
	void Abandon(JobSnapshot job, ILogger logger);
}

/// <summary>
///     What a job sees of the workflow running it: resume flag, a per-workflow logger, progress reporting for the
///     job's own <see cref="JobSnapshot" />, and the cooperative pause checkpoint.
/// </summary>
public interface IJobContext
{
	/// <summary><see langword="true" /> when the owning workflow is being resumed after a crash.</summary>
	bool IsResume { get; }

	/// <summary>The logger scoped to the owning workflow's log file, or <see langword="null" /> to use the default.</summary>
	ILogger? Logger { get; }

	/// <summary>Persists/publishes the job's latest state; <paramref name="durable" /> flushes it immediately.</summary>
	Task ReportAsync(JobSnapshot state, bool durable = false, CancellationToken ct = default);

	/// <summary>
	///     Publishes the job's live progress to listeners WITHOUT persisting it (use <see cref="ReportAsync" /> for
	///     state that must survive a crash).
	/// </summary>
	void Publish(JobSnapshot state);

	/// <summary>Blocks while the owning workflow is paused; returns immediately otherwise.</summary>
	Task CheckpointAsync(CancellationToken ct);
}