/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller
 * File: GenerationShapes.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Application.Generation.Services;
using SlideFiller.Application.Storage.Ports;
using SlideFiller.Application.Workflows.Models;
using SlideFiller.Application.Workflows.Services;
using SlideFiller.Domain.Workflows.Workflows;

namespace SlideFiller.Server;

/// <summary>Tells the board where the worksheets of a generation run belong.</summary>
internal static class GenerationShapes
{
	public static RunShape Of(Runtime runtime, IWorkspace workspace, WorkflowId id)
	{
		var run = (GenerationRun)runtime.All.First(workflow => workflow.Id == id);
		return new RunShape(run.Input.Request.SaveFolder, WorkflowLog.PathOf(workspace.WorkflowLogFolder, id),
			run.Worksheets.ToDictionary(job => job.Id, job => new WorksheetShape(job.Output.WorkbookId.ToString(),
				job.Output.Source.Workbook.Path, job.Output.Source.Worksheet.Name, job.Output.OutputPath)));
	}
}
