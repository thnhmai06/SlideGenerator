/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Logging
 * File: LogLine.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.Logging;
namespace SlideFiller.Application.Logging.Models;

/// <summary>One line of the log of a run.</summary>
/// <param name="Number">The position in the file, from 1.</param>
/// <param name="Timestamp">When it was written.</param>
/// <param name="Level">How much it matters.</param>
/// <param name="At">The level of the run it belongs to, outermost first.</param>
/// <param name="Attempt">How often the item in <paramref name="At" /> was set going, from 1.</param>
/// <param name="Content">The line as data, <c>null</c> for a technical line.</param>
/// <param name="Message">The line as one English sentence.</param>
/// <param name="Error">Technical detail, such as a stack trace.</param>
public sealed record LogLine(
	long Number,
	DateTimeOffset Timestamp,
	LogLevel Level,
	IReadOnlyList<KeyValuePair<string, object>> At,
	int Attempt,
	object? Content,
	string Message,
	string? Error);
