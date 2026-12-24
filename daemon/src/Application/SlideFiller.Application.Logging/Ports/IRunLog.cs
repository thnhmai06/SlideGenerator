/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Logging
 * File: IRunLog.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.Logging;
using SlideFiller.Application.Logging.Models;
using SlideFiller.Shared;

namespace SlideFiller.Application.Logging.Ports;

/// <summary>Where to write, already standing at one level of a run.</summary>
public interface ILog
{
	/// <summary>Goes one level deeper.</summary>
	/// <param name="level">The name of the level, such as <c>file</c>.</param>
	/// <param name="id">Which item of that level.</param>
	/// <param name="attempt">How often that item was set going; <c>null</c> keeps the number of the level above.</param>
	ILog At(string level, object id, int? attempt = null);

	/// <summary>Writes what happened.</summary>
	/// <param name="level">How much it matters.</param>
	/// <param name="content">What happened.</param>
	void Write(LogLevel level, LogContent content);

	/// <summary>Writes what went wrong.</summary>
	/// <param name="level">How much it matters.</param>
	/// <param name="problem">What went wrong.</param>
	/// <param name="error">The exception behind it.</param>
	void Write(LogLevel level, Problem problem, Exception? error = null);

	/// <summary>Writes a technical line, which carries no data.</summary>
	/// <param name="level">How much it matters.</param>
	/// <param name="message">One English sentence.</param>
	/// <param name="error">The exception behind it.</param>
	void Write(LogLevel level, string message, Exception? error = null);
}

/// <summary>The log of one run. Disposing it closes the file; later writes are dropped.</summary>
public interface IRunLog : ILog, IDisposable;

/// <summary>Opens logs of runs.</summary>
public interface IRunLogFactory
{
	/// <summary>Opens the log at <paramref name="path" />, going on after the lines it holds.</summary>
	/// <param name="path">The log file.</param>
	/// <param name="run">The run every line belongs to; <see langword="null" /> for a log of no run.</param>
	/// <param name="written">
	///	 Receives each line of <see cref="LogLevel.Information" /> and higher once it can be read, in the order of the file.
	/// </param>
	IRunLog Open(string path, string? run, Action<LogLine> written);
}
