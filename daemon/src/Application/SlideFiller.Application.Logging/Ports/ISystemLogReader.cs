/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Logging
 * File: ISystemLogReader.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Application.Logging.Models;

namespace SlideFiller.Application.Logging.Ports;

/// <summary>Reads the daemon's own log, also while it is being written.</summary>
public interface ISystemLogReader
{
	/// <summary>Reads all finished lines.</summary>
	/// <param name="logPath">The log file; a missing one has no lines.</param>
	IReadOnlyList<SystemLine> ReadAll(string logPath);
}
