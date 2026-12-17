/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Protocol
 * File: DaemonLogs.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */


using Mediator;
using SlideFiller.Application.Logging.Models;
using SlideFiller.Application.Workflows.Messages;

namespace SlideFiller.Protocol;

/// <summary>
///     Gets the entries of the daemon's own log, of the run in progress, that come after the one a client already has,
///     in file order. A client listens to <see cref="DaemonLogWritten" />, asks for the log, then drops the entries
///     whose number it already has. Lines written before the daemon could send events are only available here.
///     Their <see cref="LogEntry.Job" /> and <see cref="LogEntry.Row" /> are always <see langword="null" />.
/// </summary>
/// <param name="After">The number of the last entry the client has; 0 asks for the whole log.</param>
public sealed record GetDaemonLogs(int After) : IRequest<IReadOnlyList<LogEntry>>;

/// <summary>A line was written to the daemon's own log.</summary>
/// <param name="Entry">The entry, as <see cref="GetDaemonLogs" /> returns it.</param>
public sealed record DaemonLogWritten(LogEntry Entry) : Event;
