/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller
 * File: RunRoutes.cs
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

namespace SlideFiller.Server.Routes;

/// <summary>The requests about runs and their worksheets.</summary>
internal static class RunRoutes
{
	public static void Add(Router router, ISender sender, RunBoard board)
	{
		router.Do<Empty, RunList>("run.list", _ => Task.FromResult(board.List()));
		Runs(router, sender, "run.pause", ids => new PauseWorkflows(ids));
		Runs(router, sender, "run.resume", ids => new ResumeWorkflows(ids));
		Runs(router, sender, "run.stop", ids => new StopWorkflows(ids));
		Runs(router, sender, "run.delete", ids => new DeleteWorkflows(ids));
		Worksheets(router, sender, board, "run.worksheet.pause", jobs => new PauseJobs(jobs));
		Worksheets(router, sender, board, "run.worksheet.resume", jobs => new ResumeJobs(jobs));
		Worksheets(router, sender, board, "run.worksheet.stop", jobs => new StopJobs(jobs));
		Worksheets(router, sender, board, "run.worksheet.delete", jobs => new DeleteJobs(jobs));
		router.Do<RunMove, Outcome>("run.reorder", move => sender.Send(new ReorderWorkflows(
			[.. move.Runs.Select(RunIdOf)], move.Before is null ? null : RunIdOf(move.Before))).AsTask());
		router.Do<WorksheetMove, Outcome>("run.worksheet.reorder", move => sender.Send(new ReorderJobs(RunIdOf(move.Run),
			[.. move.Worksheets.Select(JobIdOf)], move.Before is null ? null : JobIdOf(move.Before))).AsTask());
	}

	private static void Runs(Router router, ISender sender, string name,
		Func<IReadOnlyList<WorkflowId>, IRequest<IReadOnlyList<Outcome>>> command)
	{
		router.Do<RunIds, IReadOnlyList<RunOutcome>>(name, async request =>
		{
			var outcomes = await sender.Send(command([.. request.Runs.Select(RunIdOf)])).ConfigureAwait(false);
			return [.. request.Runs.Zip(outcomes, (id, outcome) => new RunOutcome(id, outcome))];
		});
	}

	// A worksheet that is not in the workbook or run the client names is unknown, and the command does not reach it.
	private static void Worksheets(Router router, ISender sender, RunBoard board, string name,
		Func<IReadOnlyList<Told.JobRef>, IRequest<IReadOnlyList<Outcome>>> command)
	{
		router.Do<WorksheetRefs, IReadOnlyList<WorksheetOutcome>>(name, async request =>
		{
			var fitting = request.Worksheets.Select(board.Fits).ToList();
			var outcomes = new Queue<Outcome>(await sender.Send(command(
			[
				.. request.Worksheets.Where((_, i) => fitting[i])
					.Select(sheet => new Told.JobRef(RunIdOf(sheet.Run), JobIdOf(sheet.Worksheet)))
			])).ConfigureAwait(false));
			return
			[
				.. request.Worksheets.Select((sheet, i) => new WorksheetOutcome(sheet.Run, sheet.Workbook, sheet.Worksheet,
					fitting[i] ? outcomes.Dequeue() : Outcome.NotFound))
			];
		});
	}

	// An id that no daemon made names nothing, as an unknown one does.
	private static WorkflowId RunIdOf(string id)
	{
		return new WorkflowId(Guid.TryParse(id, out var value) ? value : Guid.Empty);
	}

	private static JobId JobIdOf(string id)
	{
		return new JobId(Guid.TryParse(id, out var value) ? value : Guid.Empty);
	}
}
