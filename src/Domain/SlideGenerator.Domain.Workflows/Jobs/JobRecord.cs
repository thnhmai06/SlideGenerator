/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Workflows
 * File: JobRecord.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Domain.Workflows.Jobs;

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
