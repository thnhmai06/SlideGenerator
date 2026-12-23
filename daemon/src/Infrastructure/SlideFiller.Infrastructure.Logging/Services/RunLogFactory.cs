/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Logging
 * File: RunLogFactory.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.Json;
using Microsoft.Extensions.Logging;
using SlideFiller.Application.Logging.Models;
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Infrastructure.Logging.Adapters;
using SlideFiller.Shared;

namespace SlideFiller.Infrastructure.Logging.Services;

internal sealed class RunLogFactory(ContentWriter content, TimeProvider time) : IRunLogFactory
{
	public IRunLog Open(string path, Action<LogLine> written)
	{
		var file = new LineFile(path, (writer, number, exception) => Fields(writer,
			new LogLine(0, time.GetLocalNow(), LogLevel.Error, [], 1, null,
				$"Could not announce entry {number}", exception.ToString())));
		// The log of a run is named after it, and every line of it belongs to it.
		var name = Path.GetFileNameWithoutExtension(path);
		IReadOnlyList<KeyValuePair<string, object>> at =
			Guid.TryParse(name, out _) ? [new KeyValuePair<string, object>("workflow", name)] : [];
		return new RunLog(this, file, written, at, 1);
	}

	private void Fields(Utf8JsonWriter writer, LogLine line)
	{
		writer.WriteString("timestamp", line.Timestamp);
		writer.WriteString("level", line.Level.ToString());
		writer.WriteStartObject("at");
		foreach (var (level, id) in line.At)
			switch (id)
			{
				case int value:
					writer.WriteNumber(level, value);
					break;
				case long value:
					writer.WriteNumber(level, value);
					break;
				default:
					writer.WriteString(level, id.ToString());
					break;
			}

		// A line of a run names every level, so a reader of the file finds the shape of the wire.
		if (line.At.Any(level => level.Key == "workflow"))
			foreach (var level in (ReadOnlySpan<string>)["workbook", "job", "slide"])
			{
				var named = false;
				foreach (var written in line.At) named |= written.Key == level;
				if (!named) writer.WriteNull(level);
			}

		writer.WriteEndObject();
		writer.WriteNumber("attempt", line.Attempt);
		writer.WritePropertyName("content");
		if (line.Content is null) writer.WriteNullValue();
		else content(writer, line.Content);
		writer.WriteString("message", line.Message);
		writer.WriteString("error", line.Error);
	}

	private sealed class RunLog(
		RunLogFactory factory,
		LineFile file,
		Action<LogLine> written,
		IReadOnlyList<KeyValuePair<string, object>> at,
		int attempt) : IRunLog
	{
		public ILog At(string level, object id, int? attempted = null)
		{
			return new RunLog(factory, file, written, [.. at, new KeyValuePair<string, object>(level, id)],
				attempted ?? attempt);
		}

		public void Write(LogLevel level, LogContent content)
		{
			Append(level, content, content.Message, null);
		}

		public void Write(LogLevel level, Problem problem, Exception? error = null)
		{
			Append(level, problem, problem.Message, error);
		}

		public void Write(LogLevel level, string message, Exception? error = null)
		{
			Append(level, null, message, error);
		}

		public void Dispose()
		{
			file.Dispose();
		}

		private void Append(LogLevel level, object? content, string message, Exception? error)
		{
			var line = new LogLine(0, factory.Now, level, at, attempt, content, message, error?.ToString());
			try
			{
				file.Append(writer => factory.Fields(writer, line),
					level < LogLevel.Information ? null : number => written(line with { Number = number }));
			}
			catch (IOException)
			{
				// A full disk loses a line of the log, never the work it is about.
			}
		}
	}

	private DateTimeOffset Now => time.GetLocalNow();
}
