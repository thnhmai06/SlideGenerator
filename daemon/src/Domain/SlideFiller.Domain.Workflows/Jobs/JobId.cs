/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Workflows
 * File: JobId.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Workflows.Workflows;

namespace SlideFiller.Domain.Workflows.Jobs;

/// <summary>Identifier of a job, unique and never reused.</summary>
public readonly record struct JobId(Guid Value)
{
	/// <summary>Creates a new identifier.</summary>
	public static JobId New()
	{
		return new JobId(Guid.CreateVersion7());
	}

	/// <inheritdoc />
	public override string ToString()
	{
		return Value.ToString();
	}
}

/// <summary>Address of a job: its run and itself.</summary>
public readonly record struct JobRef(WorkflowId Workflow, JobId Job);
