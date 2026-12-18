/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller
 * File: SystemLogs.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */


namespace SlideFiller;

/// <summary>The log files the daemon leaves in <c>Logs/System</c>, one per run.</summary>
internal static class SystemLogs
{
	/// <summary>How many log files stay, the current run's included.</summary>
	public const int Kept = 20;

	/// <summary>
	///     Deletes the oldest log files of the folder, keeping the newest <paramref name="keep" /> and always the file of the
	///     current run. Their names are the start time, so the names order them. A file that cannot be deleted is left.
	/// </summary>
	/// <param name="folder">The folder of the system logs.</param>
	/// <param name="current">The log file of this run.</param>
	/// <param name="keep">How many files stay, the current one included.</param>
	public static void Prune(string folder, string current, int keep)
	{
		var old = Directory.EnumerateFiles(folder, "*.log")
			.Where(path => !string.Equals(path, current, StringComparison.Ordinal))
			.OrderByDescending(path => path, StringComparer.Ordinal)
			.Skip(keep - 1);
		foreach (var path in old)
			try
			{
				File.Delete(path);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				// Left for the next start; a file in use must not stop the daemon.
			}
	}
}
