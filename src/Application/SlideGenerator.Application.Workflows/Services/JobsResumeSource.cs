/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: JobsResumeSource.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Logging.Ports;
using SlideGenerator.Application.Workflows.Persistence;
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Domain.Workflows;
using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Application.Workflows.Services;

/// <summary>
///     Finds workflows left non-terminal by a crash and rebuilds everything
///     <see cref="IWorkflowEngine{TKey,TState}" /> needs to resume them — including a <see cref="LoggingWorkflowRunner" />
///     writing to the same log file the original run used, read from the persisted <see cref="WorkflowRecord" />.
///     Each workflow's own unfinished jobs are re-read by <see cref="JobsWorkflow" /> when it runs.
/// </summary>
internal sealed class JobsResumeSource(
	IWorkflowsRepository workflowsRepository,
	JobsWorkflow jobsWorkflow,
	IFileLoggerFactory fileLoggerFactory,
	ILogNotifier logNotifier) : IWorkflowResumeSource<string, WorkflowSnapshot>
{
	/// <inheritdoc />
	public async Task<IReadOnlyList<PendingWorkflow<string, WorkflowSnapshot>>> GetPendingWorkflowsAsync(
		CancellationToken ct)
	{
		var nonTerminal = await workflowsRepository.GetNonTerminalAsync(ct).ConfigureAwait(false);
		var result = new List<PendingWorkflow<string, WorkflowSnapshot>>(nonTerminal.Count);
		foreach (var record in nonTerminal)
		{
			// A workflow that was Paused before the crash resumes as plain Running — there is no persisted "why".
			var state = new WorkflowSnapshot(record.WorkflowId, WorkflowStatus.Running, DateTimeOffset.UtcNow);
			var runner =
				new LoggingWorkflowRunner(record.LogPath, jobsWorkflow, fileLoggerFactory, logNotifier);
			result.Add(new PendingWorkflow<string, WorkflowSnapshot>(record.WorkflowId, state, runner));
		}

		return result;
	}
}