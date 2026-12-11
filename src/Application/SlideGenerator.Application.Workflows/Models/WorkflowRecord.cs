/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: WorkflowRecord.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Application.Workflows.Models;

/// <summary>The persisted form of a workflow.</summary>
/// <param name="Id">The workflow id.</param>
/// <param name="Kind">The discriminator that picks the <see cref="Ports.IWorkflowFactory" /> to restore it.</param>
/// <param name="Name">The display name.</param>
/// <param name="Input">The workflow's input record, serialized by the state codec.</param>
/// <param name="Status">The persisted status.</param>
/// <param name="Created">When the workflow was created.</param>
/// <param name="Finished">When the workflow reached a terminal status, if it has.</param>
public sealed record WorkflowRecord(
	WorkflowId Id,
	string Kind,
	string Name,
	string Input,
	WorkflowStatus Status,
	DateTimeOffset Created,
	DateTimeOffset? Finished);

/// <summary>The persisted form of a job: its status and its last saved state.</summary>
/// <param name="WorkflowId">The owning workflow.</param>
/// <param name="Index">The job's position in the workflow; with <paramref name="WorkflowId" /> it is the key.</param>
/// <param name="Kind">The job's discriminator.</param>
/// <param name="Status">The persisted status.</param>
/// <param name="State">The job's state, serialized by the state codec.</param>
/// <param name="Updated">When the record was last written.</param>
public sealed record JobRecord(
	WorkflowId WorkflowId,
	int Index,
	string Kind,
	JobStatus Status,
	string State,
	DateTimeOffset Updated);
