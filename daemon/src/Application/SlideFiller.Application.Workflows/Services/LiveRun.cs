/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Workflows
 * File: LiveRun.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Application.Workflows.Services;

// What the runtime keeps of one run; read and written under its lock.
internal sealed class LiveRun(Workflow workflow, RunFile file)
{
	public Workflow Workflow { get; } = workflow;

	public RunFile File { get; } = file;

	public RunLog Log { get; } = new(file);

	// Executions of its jobs.
	public int Active { get; set; }

	// The clean-up that the next execution waits for.
	public Task Idle { get; set; } = Task.CompletedTask;

	public bool Deleting { get; set; }

	public bool Removed { get; set; }

	// Deletions from the store that are under way; the name stays taken until they are done.
	public List<Task> Erasing { get; } = [];

	// Completes when the name of a removed run is free again.
	public TaskCompletionSource Gone { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

	// Whether its end was already written.
	public bool Over { get; set; }

	// The row that was last told.
	public Models.WorkflowView? Published { get; set; }

	// The input never changes, so it is encoded once.
	public string? Input { get; set; }
}
