/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Logging
 * File: IFileLoggerFactory.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.Logging;
using SlideFiller.Application.Logging.Models;

namespace SlideFiller.Application.Logging.Ports;

/// <summary>
///     Creates file-backed <see cref="ILoggerFactory" /> instances for isolated log files.
/// </summary>
public interface IFileLoggerFactory
{
	/// <summary>
	///     Creates an <see cref="ILoggerFactory" /> that writes all log events to a specific file. Entries are
	///     numbered from the ones the file already holds, so closing and opening the same file keeps counting.
	/// </summary>
	/// <param name="filePath">The file path to write log events to.</param>
	/// <param name="scopePropertyNames">
	///     Ordered ambient property names (pushed via <c>ILogger.BeginScope</c>) to join
	///     into each event's scope path — e.g. <c>["RequestId", "JobId", "RowIndex"]</c>. This module has no
	///     notion of what a scope means; the caller owns the property names. The second and third levels reach
	///     <see cref="LogEntry.Job" /> and <see cref="LogEntry.Row" />. <see langword="null" /> or empty
	///     yields an empty scope path for every event.
	/// </param>
	/// <param name="onLogEvent">
	///     Optional callback invoked for every entry written through this factory, after its line is in the file
	///     and under the lock that numbers it: calls follow the file order and an announced entry can already be
	///     read back. It must return quickly. An exception it throws is swallowed and the line stays in the file.
	///     Used to forward entries to a client in real time.
	/// </param>
	/// <returns>A configured <see cref="ILoggerFactory" /> backed by the specified file.</returns>
	ILoggerFactory CreateFile(
		string filePath, IReadOnlyList<string>? scopePropertyNames = null, Action<LogEntry>? onLogEvent = null);
}