/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: SubWorkflowJob.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Workflows.Models;
using DomainJob = SlideGenerator.Domain.Workflows.Jobs.Job;

namespace SlideGenerator.Application.Workflows.Services;

/// <summary>
///     A child <see cref="Workflow" /> that runs as one job of its parent: add it with
///     <c>Add(new SubWorkflowJob(child))</c>.
///     The child's own jobs are transient: they are neither persisted nor published, and a child that did not
///     complete restarts from its first job. The <see cref="WorkflowRunner" /> executes the child itself.
/// </summary>
/// <param name="child">The child workflow.</param>
public sealed class SubWorkflowJob(Workflow child) : Job(new DomainJob("workflow.child"))
{
	/// <summary>The child workflow.</summary>
	public Workflow Child { get; } = child;

	/// <summary>The child's jobs take the gate themselves; holding a slot here too could deadlock a small limit.</summary>
	public override bool UsesGate => false;

	/// <inheritdoc />
	public override Task RunAsync(JobRun run, CancellationToken ct)
	{
		throw new NotSupportedException("The runner executes a child workflow itself.");
	}
}