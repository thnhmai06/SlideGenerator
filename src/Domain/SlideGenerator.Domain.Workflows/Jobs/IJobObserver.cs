/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Workflows
 * File: IJobObserver.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Domain.Workflows.Jobs;

/// <summary>
///     The one way a job tells the outside that its state changed. The runner that drives a workflow implements it
///     (persisting and publishing); a workflow nobody observes simply stays silent.
/// </summary>
public interface IJobObserver
{
	/// <summary>A job set its state; the observer persists it.</summary>
	/// <param name="job">The job, whose state is already the new one.</param>
	/// <param name="progress">The progress the new state shows.</param>
	/// <param name="durable">Write it now instead of queueing it.</param>
	Task SavedAsync(Job job, JobProgress progress, bool durable);

	/// <summary>A job shows progress that is not saved.</summary>
	/// <param name="job">The job.</param>
	/// <param name="progress">The progress to show.</param>
	void Shown(Job job, JobProgress progress);
}
