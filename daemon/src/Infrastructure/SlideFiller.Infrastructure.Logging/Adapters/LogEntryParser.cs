/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Logging
 * File: LogEntryParser.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */


using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using SlideFiller.Application.Logging.Models;

namespace SlideFiller.Infrastructure.Logging.Adapters;

/// <summary>
///     The one rule that turns the text <see cref="FileLogFormatter" /> writes back into entries. The sink and the
///     reader both use it, so the number an event carries is the number the file gives that entry.
/// </summary>
/// <remarks>
///     A line that matches the header shape starts an entry. A line that starts with a space or a tab belongs to the
///     entry above (the exception detail). Any other line is ignored, which keeps a torn line from joining an entry.
/// </remarks>
internal static partial class LogEntryParser
{
	/// <summary>Reads the entries in <paramref name="reader" />, numbered from 1.</summary>
	/// <param name="reader">The text of a log file.</param>
	public static List<LogEntry> Parse(TextReader reader)
	{
		var entries = new List<LogEntry>();
		var detail = new List<string>();

		void Close()
		{
			if (entries.Count > 0 && detail.Count > 0)
				entries[^1] = entries[^1] with { Error = string.Join('\n', detail) };
			detail.Clear();
		}

		while (reader.ReadLine() is { } line)
		{
			if (ParseHeader(line, entries.Count + 1) is { } entry)
			{
				Close();
				entries.Add(entry);
			}
			else if (line.Length > 0 && line[0] is ' ' or '\t')
			{
				detail.Add(line);
			}
		}

		Close();
		return entries;
	}

	private static LogEntry? ParseHeader(string line, int number)
	{
		var match = HeaderPattern().Match(line);
		if (!match.Success
		    || !DateTimeOffset.TryParseExact(match.Groups["ts"].Value, FileLogFormatter.TimestampFormat,
			    CultureInfo.InvariantCulture, DateTimeStyles.None, out var timestamp)
		    || ToLevel(match.Groups["level"].Value) is not { } level)
			return null;

		var path = match.Groups["path"].Value.Split('/');
		return new LogEntry(number, timestamp, level, Segment(path, 1), Segment(path, 2), match.Groups["msg"].Value, null);
	}

	private static int? Segment(string[] path, int index)
	{
		return index < path.Length
		       && int.TryParse(path[index], NumberStyles.None, CultureInfo.InvariantCulture, out var value)
			? value
			: null;
	}

	private static LogLevel? ToLevel(string abbreviation)
	{
		return abbreviation switch
		{
			"VRB" => LogLevel.Trace,
			"DBG" => LogLevel.Debug,
			"INF" => LogLevel.Information,
			"WRN" => LogLevel.Warning,
			"ERR" => LogLevel.Error,
			"FTL" => LogLevel.Critical,
			_ => null
		};
	}

	[GeneratedRegex(@"^\[(?<ts>[^\]]+)\] \[(?<logger>[^/\]]*)/(?<path>[^\]]*)\] (?<level>\w{3}): (?<msg>.*)$")]
	private static partial Regex HeaderPattern();
}
