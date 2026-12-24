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
using SlideFiller.Shared;

namespace SlideFiller.Server;

/// <summary>Tells the board where the worksheets of a generation run belong.</summary>
internal static class GenerationShapes
{
	public static RunShape Of(Runtime runtime, IWorkspace workspace, string name)
	{
		var run = (GenerationRun)runtime.All.First(workflow => Naming.Names.Equals(workflow.Name, name));
		return new RunShape(run.Input.Request.SaveFolder, WorkflowLog.PathOf(workspace.WorkflowLogFolder, run.Name),
			run.Worksheets.ToDictionary(job => job.Name, job => new WorksheetShape(job.Output.WorkbookName,
				job.Output.Name, job.Output.Source.Workbook.Path, job.Output.Source.Worksheet.Name, job.Output.OutputPath)));
	}
}
