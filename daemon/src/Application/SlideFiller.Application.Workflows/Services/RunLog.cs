/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Workflows
 * File: RunLog.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.Logging;
using SlideFiller.Application.Logging.Models;
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Shared;

namespace SlideFiller.Application.Workflows.Services;

// The log file of one run: opened by the first line, closed while the run is idle, opened again by a later line.
internal sealed class RunFile(Func<IRunLog> open, Action<Exception> unopened)
{
	private readonly Lock _lock = new();
	private IRunLog? _log;
	private bool _dropped;
	private bool _warned;

	public void Write(Func<ILog, ILog> at, Action<ILog> write)
	{
		lock (_lock)
		{
			if (_dropped) return;
			if (_log is null)
				try
				{
					_log = open();
				}
				catch (Exception ex)
				{
					if (!_warned) unopened(ex);
					_warned = true;
					return;
				}

			write(at(_log));
		}
	}

	public void Close()
	{
		lock (_lock)
		{
			_log?.Dispose();
			_log = null;
		}
	}

	// Closes for good, before the file is deleted.
	public void Drop()
	{
		lock (_lock)
		{
			_dropped = true;
			Close();
		}
	}
}

internal sealed class RunLog(RunFile file, Func<ILog, ILog>? at = null) : ILog
{
	private readonly Func<ILog, ILog> _at = at ?? (log => log);

	public ILog At(string level, object id, int? attempt = null)
	{
		return new RunLog(file, log => _at(log).At(level, id, attempt));
	}

	public void Write(LogLevel level, LogContent content)
	{
		file.Write(_at, log => log.Write(level, content));
	}

	public void Write(LogLevel level, Problem problem, Exception? error = null)
	{
		file.Write(_at, log => log.Write(level, problem, error));
	}

	public void Write(LogLevel level, string message, Exception? error = null)
	{
		file.Write(_at, log => log.Write(level, message, error));
	}
}
