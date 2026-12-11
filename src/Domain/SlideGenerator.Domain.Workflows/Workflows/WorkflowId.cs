/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Workflows
 * File: WorkflowId.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Domain.Workflows.Workflows;

/// <summary>Identifies a workflow. Time-ordered, so ids sort by creation.</summary>
/// <param name="Value">The underlying GUID (version 7).</param>
public readonly record struct WorkflowId(Guid Value)
{
	/// <summary>Creates a new, unique id.</summary>
	public static WorkflowId New()
	{
		return new WorkflowId(Guid.CreateVersion7());
	}

	/// <inheritdoc />
	public override string ToString()
	{
		return Value.ToString();
	}
}
