/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Workflows
 * File: JobStatus.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Domain.Workflows.Jobs;

/// <summary>The persisted lifecycle status of a job. Only the owning workflow writes it.</summary>
public enum JobStatus : byte
{
	/// <summary>Not started yet.</summary>
	Pending,

	/// <summary>Running now.</summary>
	Running,

	/// <summary>Interrupted by a pause or a shutdown; it restarts from its last saved state.</summary>
	Paused,

	/// <summary>Finished successfully.</summary>
	Complete,

	/// <summary>Threw an exception; its dependents are skipped.</summary>
	Failed,

	/// <summary>Stopped by the user before it finished.</summary>
	Cancelled,

	/// <summary>Never ran: a dependency did not complete or its condition was false.</summary>
	Skipped
}
