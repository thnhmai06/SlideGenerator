/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: IWorkflowFactory.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Domain.Workflows.Workflows;
using Workflow = SlideGenerator.Application.Workflows.Services.Workflow;

namespace SlideGenerator.Application.Workflows.Ports;

/// <summary>Rebuilds the workflows of one kind from their stored record. Each module registers its own.</summary>
public interface IWorkflowFactory
{
	/// <summary>The <see cref="Workflow.Kind" /> this factory restores.</summary>
	string Kind { get; }

	/// <summary>
	///     Builds the workflow from its stored input. The same input gives the same jobs in the same order; the
	///     runtime restores their statuses and states afterwards.
	/// </summary>
	Workflow Restore(WorkflowRecord record);
}
