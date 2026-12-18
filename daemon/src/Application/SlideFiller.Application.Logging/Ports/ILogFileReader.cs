/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Logging
 * File: ILogFileReader.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Application.Logging.Models;

namespace SlideFiller.Application.Logging.Ports;

/// <summary>
///     Reads a log file back into <see cref="LogEntry" /> records, straight from disk on every call: logs are
///     deliberately not cached in memory.
/// </summary>
public interface ILogFileReader
{
	/// <summary>
	///     Reads every entry of <paramref name="logPath" />, with the exception detail written under it. The file
	///     may be open for writing. Returns an empty list if the file doesn't exist.
	/// </summary>
	IReadOnlyList<LogEntry> ReadAll(string logPath);
}