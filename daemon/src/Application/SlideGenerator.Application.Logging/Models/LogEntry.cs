/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Logging
 * File: LogEntry.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Application.Logging.Models;

/// <summary>A single log line captured from the workflow log file, attributed to a Request/Job/Row scope.</summary>
public sealed record LogEntry
{
	/// <summary>Gets the timestamp when this line was written.</summary>
	public required DateTimeOffset Timestamp { get; init; }

	/// <summary>
	///     Gets the scope path this line belongs to: <c>"&lt;workflowId&gt;"</c>,
	///     <c>"&lt;workflowId&gt;/&lt;jobId&gt;"</c>, or <c>"&lt;workflowId&gt;/&lt;jobId&gt;/&lt;rowIndex&gt;"</c>.
	/// </summary>
	public required string Path { get; init; }

	/// <summary>Gets the log level abbreviation (e.g. <c>"INF"</c>, <c>"WRN"</c>, <c>"ERR"</c>).</summary>
	public required string Level { get; init; }

	/// <summary>Gets the rendered log message.</summary>
	public required string Info { get; init; }
}