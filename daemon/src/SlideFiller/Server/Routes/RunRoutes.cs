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
		router.Do<RunMove, Outcome>("run.reorder",
			move => sender.Send(new ReorderWorkflows(move.Runs, move.Before)).AsTask());
		router.Do<WorksheetMove, Outcome>("run.worksheet.reorder", async move =>
		{
			// A worksheet the run does not have names no job.
			string? JobOf(WorksheetName sheet)
			{
				return board.Find(new WorksheetRef(move.Run, sheet.Workbook, sheet.Worksheet));
			}

			var jobs = move.Worksheets.Select(JobOf).ToList();
			var before = move.Before is null ? null : JobOf(move.Before);
			if (jobs.Contains(null) || (move.Before is not null && before is null)) return Outcome.NotFound;

			return await sender.Send(new ReorderJobs(move.Run, [.. jobs.OfType<string>()], before))
				.ConfigureAwait(false);
		});
	}

	private static void Runs(Router router, ISender sender, string name,
		Func<IReadOnlyList<string>, IRequest<IReadOnlyList<Outcome>>> command)
	{
		router.Do<RunIds, IReadOnlyList<RunOutcome>>(name, async request =>
		{
			var outcomes = await sender.Send(command(request.Runs)).ConfigureAwait(false);
			return [.. request.Runs.Zip(outcomes, (id, outcome) => new RunOutcome(id, outcome))];
		});
	}

	// A worksheet that is not in the workbook or run the client names is unknown, and the command does not reach it.
	private static void Worksheets(Router router, ISender sender, RunBoard board, string name,
		Func<IReadOnlyList<Told.JobRef>, IRequest<IReadOnlyList<Outcome>>> command)
	{
		router.Do<WorksheetRefs, IReadOnlyList<WorksheetOutcome>>(name, async request =>
		{
			var found = request.Worksheets.Select(board.Find).ToList();
			var outcomes = new Queue<Outcome>(await sender.Send(command(
			[
				.. request.Worksheets.Zip(found).Where(pair => pair.Second is not null)
					.Select(pair => new Told.JobRef(pair.First.Run, pair.Second!))
			])).ConfigureAwait(false));
			return
			[
				.. request.Worksheets.Select((sheet, i) => new WorksheetOutcome(sheet.Run, sheet.Workbook, sheet.Worksheet,
					found[i] is not null ? outcomes.Dequeue() : Outcome.NotFound))
			];
		});
	}
}
