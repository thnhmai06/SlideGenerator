/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller
 * File: DaemonLog.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Application.Logging.Models;
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Protocol;

namespace SlideFiller.Server;

/// <summary>
///     The daemon's own log of this run: where its file is, and the bridge that turns each entry the file takes into an
///     event. The log file exists before the container does, so the events start flowing once the daemon
///     <see cref="Attach" />es the publisher; what was written before is only available through
///     <see cref="GetDaemonLogs" />.
/// </summary>
/// <param name="path">The log file of this run; empty when the daemon has none.</param>
internal sealed class DaemonLog(string path)
{
	private volatile Action<LogEntry>? _announce;

	/// <summary>The log file of this run.</summary>
	public string Path => path;

	/// <summary>Called by the log file's sink with each line once it is in the file. It only queues work.</summary>
	/// <param name="line">The line.</param>
	public void Write(SystemLine line)
	{
		_announce?.Invoke(Entry(line));
	}

	/// <summary>The line in the shape clients get it.</summary>
	public static LogEntry Entry(SystemLine line)
	{
		return new LogEntry((int)line.Number, line.Timestamp, line.Level, null, null, line.Message, line.Error);
	}

	/// <summary>Starts publishing the entries as <see cref="DaemonLogWritten" /> events.</summary>
	/// <param name="events">Where the events go.</param>
	public void Attach(IEventPublisher events)
	{
		_announce = entry => events.Publish(new DaemonLogWritten(entry));
	}

	/// <summary>Stops publishing, before the container that owns the publisher goes away.</summary>
	public void Detach()
	{
		_announce = null;
	}
}