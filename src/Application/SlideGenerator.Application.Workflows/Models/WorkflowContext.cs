/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: WorkflowContext.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.Logging;
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Application.Workflows.Models;

/// <summary>The dependencies a workflow and its jobs use while they live in the runtime.</summary>
/// <param name="Clock">The time source.</param>
/// <param name="Store">Where statuses and job states are persisted.</param>
/// <param name="Codec">Serializes job states and workflow inputs.</param>
/// <param name="Events">Where events are published.</param>
/// <param name="Gate">The shared cap on concurrently running jobs.</param>
/// <param name="Logs">Opens the log of one workflow; the workflow closes it when its run ends.</param>
/// <param name="DropLog">Deletes the log of one workflow.</param>
public sealed record WorkflowContext(
	TimeProvider Clock,
	IWorkflowStore Store,
	IStateCodec Codec,
	IEventPublisher Events,
	JobGate Gate,
	Func<WorkflowId, ILoggerFactory> Logs,
	Action<WorkflowId> DropLog);
