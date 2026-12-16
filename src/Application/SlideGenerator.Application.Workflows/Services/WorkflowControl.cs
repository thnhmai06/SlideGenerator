/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: WorkflowControl.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Domain.Workflows.Control;

namespace SlideGenerator.Application.Workflows.Services;

/// <summary>Control of a workflow that lives in the runtime: forwards to the <see cref="WorkflowRunner" /> that runs it.</summary>
public static class WorkflowControl
{
	/// <summary>Pauses a running workflow; returns once the run has unwound.</summary>
	/// <param name="workflow">A workflow started or recovered by the runtime.</param>
	public static Task<ControlOutcome> PauseAsync(this Workflow workflow)
	{
		return RunnerOf(workflow).PauseAsync();
	}

	/// <summary>Resumes a paused workflow.</summary>
	/// <param name="workflow">A workflow started or recovered by the runtime.</param>
	public static Task<ControlOutcome> ResumeAsync(this Workflow workflow)
	{
		return RunnerOf(workflow).ResumeAsync();
	}

	/// <summary>Stops a workflow that has not finished.</summary>
	/// <param name="workflow">A workflow started or recovered by the runtime.</param>
	public static Task<ControlOutcome> StopAsync(this Workflow workflow)
	{
		return RunnerOf(workflow).StopAsync();
	}

	/// <summary>Pauses one running or waiting job.</summary>
	/// <param name="workflow">A workflow started or recovered by the runtime.</param>
	/// <param name="job">The job index.</param>
	public static Task<ControlOutcome> PauseJobAsync(this Workflow workflow, int job)
	{
		return RunnerOf(workflow).PauseJobAsync(job);
	}

	/// <summary>Resumes one job that is paused, failed or not started.</summary>
	/// <param name="workflow">A workflow started or recovered by the runtime.</param>
	/// <param name="job">The job index.</param>
	public static Task<ControlOutcome> ResumeJobAsync(this Workflow workflow, int job)
	{
		return RunnerOf(workflow).ResumeJobAsync(job);
	}

	/// <summary>Stops one job that has not finished.</summary>
	/// <param name="workflow">A workflow started or recovered by the runtime.</param>
	/// <param name="job">The job index.</param>
	public static Task<ControlOutcome> StopJobAsync(this Workflow workflow, int job)
	{
		return RunnerOf(workflow).StopJobAsync(job);
	}

	/// <summary>A task that completes when the current run, if any, has unwound.</summary>
	/// <param name="workflow">A workflow started or recovered by the runtime.</param>
	public static Task WaitIdleAsync(this Workflow workflow)
	{
		return RunnerOf(workflow).WaitIdleAsync();
	}

	private static WorkflowRunner RunnerOf(Workflow workflow)
	{
		return workflow.Runner
		       ?? throw new InvalidOperationException("The workflow is not attached to a runtime.");
	}
}