/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Storage
 * File: IWorkspace.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Application.Storage.Ports;

/// <summary>
///     Where the application keeps its working files; implemented by the host environment.
/// </summary>
public interface IWorkspace
{
	/// <summary>Gets the folder holding one sub-folder of downloads per run.</summary>
	string CacheRoot { get; }

	/// <summary>Gets the folder holding one sub-folder of work in progress per run.</summary>
	string WorkingRoot { get; }

	/// <summary>Gets the folder holding the log of each run.</summary>
	string RunLogFolder { get; }
}
