/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller
 * File: GetDaemonLogsHandler.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideFiller.Application.Logging.Models;
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Protocol;

namespace SlideFiller.Server;

/// <summary>Reads the daemon's log file of this run, from the entry after the one the client has.</summary>
internal sealed class GetDaemonLogsHandler(DaemonLog log, ISystemLogReader reader)
	: IRequestHandler<GetDaemonLogs, IReadOnlyList<LogEntry>>
{
	/// <inheritdoc />
	public ValueTask<IReadOnlyList<LogEntry>> Handle(GetDaemonLogs request, CancellationToken ct)
	{
		return ValueTask.FromResult<IReadOnlyList<LogEntry>>(
			[.. reader.ReadAll(log.Path).Where(line => line.Number > request.After).Select(DaemonLog.Entry)]);
	}
}