/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller
 * File: WorkflowRoutes.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Domain.Workflows.Workflows;
using SlideFiller.Protocol.Contract;
using Told = SlideFiller.Domain.Workflows.Jobs;
using JobRef = SlideFiller.Protocol.Contract.JobRef;

namespace SlideFiller.Server.Routes;

/// <summary>The requests about runs and their files.</summary>
internal static class WorkflowRoutes
{
	public static void Add(Router router, ISender sender, RunBoard board)
	{
		router.Do<Empty, WorkflowList>("workflow.list", _ => Task.FromResult(board.List()));
		Runs(router, sender, "workflow.pause", ids => new PauseWorkflows(ids));
		Runs(router, sender, "workflow.resume", ids => new ResumeWorkflows(ids));
		Runs(router, sender, "workflow.stop", ids => new StopWorkflows(ids));
		Runs(router, sender, "workflow.delete", ids => new DeleteWorkflows(ids));
		Files(router, sender, board, "workflow.job.pause", jobs => new PauseJobs(jobs));
		Files(router, sender, board, "workflow.job.resume", jobs => new ResumeJobs(jobs));
		Files(router, sender, board, "workflow.job.stop", jobs => new StopJobs(jobs));
		Files(router, sender, board, "workflow.job.delete", jobs => new DeleteJobs(jobs));
		router.Do<WorkflowMove, Outcome>("workflow.reorder", move => sender.Send(new ReorderWorkflows(
			[.. move.Workflows.Select(Run)], move.Before is null ? null : Run(move.Before))).AsTask());
		router.Do<JobMove, Outcome>("workflow.job.reorder", move => sender.Send(new ReorderJobs(Run(move.Workflow),
			[.. move.Jobs.Select(File)], move.Before is null ? null : File(move.Before))).AsTask());
	}

	private static void Runs(Router router, ISender sender, string name,
		Func<IReadOnlyList<WorkflowId>, IRequest<IReadOnlyList<Outcome>>> command)
	{
		router.Do<WorkflowIds, IReadOnlyList<WorkflowOutcome>>(name, async request =>
		{
			var outcomes = await sender.Send(command([.. request.Workflows.Select(Run)])).ConfigureAwait(false);
			return [.. request.Workflows.Zip(outcomes, (id, outcome) => new WorkflowOutcome(id, outcome))];
		});
	}

	// A file that is not in the workbook or run the client names is unknown, and the command does not reach it.
	private static void Files(Router router, ISender sender, RunBoard board, string name,
		Func<IReadOnlyList<Told.JobRef>, IRequest<IReadOnlyList<Outcome>>> command)
	{
		router.Do<JobRefs, IReadOnlyList<JobOutcome>>(name, async request =>
		{
			var fitting = request.Jobs.Select(board.Fits).ToList();
			var outcomes = new Queue<Outcome>(await sender.Send(command(
			[
				.. request.Jobs.Where((_, i) => fitting[i])
					.Select(job => new Told.JobRef(Run(job.Workflow), File(job.Job)))
			])).ConfigureAwait(false));
			return
			[
				.. request.Jobs.Select((job, i) => new JobOutcome(job.Workflow, job.Workbook, job.Job,
					fitting[i] ? outcomes.Dequeue() : Outcome.NotFound))
			];
		});
	}

	// An id that no daemon made names nothing, as an unknown one does.
	private static WorkflowId Run(string id)
	{
		return new WorkflowId(Guid.TryParse(id, out var value) ? value : Guid.Empty);
	}

	private static JobId File(string id)
	{
		return new JobId(Guid.TryParse(id, out var value) ? value : Guid.Empty);
	}
}
