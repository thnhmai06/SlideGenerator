/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Logging
 * File: LogEntry.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.Logging;

namespace SlideFiller.Application.Logging.Models;

/// <summary>
///     One entry of a log file: a line and the exception detail written under it. The same record is read from
///     the file, answered to a request and sent in an event. Its wire names are camelCase.
/// </summary>
/// <param name="Number">
///     The 1-based position of the entry in its file, counted in entries and not in physical lines. It is
///     assigned when the entry is written and continues from the entries already in the file.
/// </param>
/// <param name="Timestamp">When the entry was written.</param>
/// <param name="Level">The level the entry was written at.</param>
/// <param name="Job">
///     The second level of the scope the entry was written under, or <see langword="null" /> above it. The scope
///     names are the caller's; this module only hands the second and third levels on as numbers.
/// </param>
/// <param name="Row">The third level of the scope, or <see langword="null" /> above it.</param>
/// <param name="Message">The rendered message, on one line.</param>
/// <param name="Error">The exception detail written under the entry, or <see langword="null" />.</param>
public sealed record LogEntry(
	int Number,
	DateTimeOffset Timestamp,
	LogLevel Level,
	int? Job,
	int? Row,
	string Message,
	string? Error);
