/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Logging
 * File: SystemLogSink.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting.Display;
using SlideFiller.Application.Logging.Models;

namespace SlideFiller.Infrastructure.Logging.Adapters;

/// <summary>
///	 Writes the daemon's own log, one JSON object per line, and hands each line of Information and higher to
///	 <c>written</c> once it can be read, in the order of the file.
/// </summary>
public sealed class SystemLogSink(string path, Action<SystemLine>? written) : ILogEventSink, IDisposable
{
	// "lj" writes a string value as it is; RenderMessage would put it in quotes.
	private static readonly MessageTemplateTextFormatter Message = new("{Message:lj}", CultureInfo.InvariantCulture);

	private readonly LineFile _file = new(path, (writer, number, exception) => Fields(writer,
		new SystemLine(0, DateTimeOffset.Now, LogLevel.Error, $"Could not announce entry {number}",
			exception.ToString())));

	/// <inheritdoc />
	public void Dispose()
	{
		_file.Dispose();
	}

	/// <inheritdoc />
	public void Emit(LogEvent logEvent)
	{
		using var text = new StringWriter(CultureInfo.InvariantCulture);
		Message.Format(logEvent, text);
		// Both enums run from the least to the most severe, with the same six steps.
		var line = new SystemLine(0, logEvent.Timestamp, (LogLevel)logEvent.Level, text.ToString(),
			logEvent.Exception?.ToString());

		_file.Append(writer => Fields(writer, line),
			written is null || line.Level < LogLevel.Information
				? null
				: number => written(line with { Number = number }));
	}

	private static void Fields(Utf8JsonWriter writer, SystemLine line)
	{
		writer.WriteString("timestamp", line.Timestamp);
		writer.WriteString("level", line.Level.ToString());
		writer.WriteString("message", line.Message);
		writer.WriteString("error", line.Error);
	}
}
