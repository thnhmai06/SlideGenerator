/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Workflows
 * File: JobRecord.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Workflows;

namespace SlideFiller.Domain.Workflows.Jobs;

/// <summary>A job as it is stored; <paramref name="Error" /> and <paramref name="State" /> are encoded text.</summary>
public sealed record JobRecord(
	WorkflowId WorkflowId,
	JobId Id,
	string Kind,
	Status Status,
	long Order,
	int Attempt,
	int Warnings,
	DateTimeOffset? Finished,
	string? Error,
	string State,
	DateTimeOffset Updated);
