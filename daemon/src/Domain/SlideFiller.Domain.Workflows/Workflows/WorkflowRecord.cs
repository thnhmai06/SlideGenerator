/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Workflows
 * File: WorkflowRecord.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Domain.Workflows.Workflows;

/// <summary>A run as it is stored; its status follows from its jobs.</summary>
public sealed record WorkflowRecord(
	WorkflowId Id,
	string Kind,
	string Name,
	string Input,
	long? Order,
	int Attempt,
	DateTimeOffset Created,
	DateTimeOffset? Finished);
