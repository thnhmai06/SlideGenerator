/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Workflows
 * File: WorkflowView.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Domain.Workflows.Workflows;
using SlideFiller.Shared;

namespace SlideFiller.Application.Workflows.Models;

/// <summary>A run as it stands; <paramref name="Order" /> is <see langword="null" /> while it is not in the queue.</summary>
public sealed record WorkflowView(
	WorkflowId Id,
	string Kind,
	string Name,
	Status Status,
	long? Order,
	DateTimeOffset Created,
	DateTimeOffset? Finished,
	int Attempt,
	int Warnings,
	IReadOnlyList<JobView> Jobs);

/// <summary>A job as it stands; <paramref name="Order" /> is <see langword="null" /> while it is not in the queue.</summary>
public sealed record JobView(
	JobId Id,
	string Kind,
	Status Status,
	long? Order,
	DateTimeOffset? Finished,
	int Attempt,
	int Warnings,
	Problem? Error,
	int Current,
	int? Total);
