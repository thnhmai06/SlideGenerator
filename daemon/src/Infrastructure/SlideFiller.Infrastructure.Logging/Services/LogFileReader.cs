/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Logging
 * File: LogFileReader.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Application.Logging.Models;
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Infrastructure.Logging.Adapters;

namespace SlideFiller.Infrastructure.Logging.Services;

/// <summary>
///     Reads a log file written by <see cref="FileLogFormatter" /> back into entries, with <see cref="LogEntryParser" />.
/// </summary>
internal sealed class LogFileReader : ILogFileReader
{
	/// <inheritdoc />
	public IReadOnlyList<LogEntry> ReadAll(string logPath)
	{
		if (!File.Exists(logPath)) return [];

		using var stream =
			new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
		using var reader = new StreamReader(stream);
		return LogEntryParser.Parse(reader);
	}
}