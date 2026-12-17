/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Logging
 * File: NumberedFileSink.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */


using System.Globalization;
using System.Text;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting;
using SlideFiller.Application.Logging.Models;

namespace SlideFiller.Infrastructure.Logging.Adapters;

/// <summary>
///     Writes entries to a log file and announces each one. Under one lock it numbers the entry, writes its text,
///     flushes it and calls back, so the callbacks follow the file order and an announced entry can already be read.
/// </summary>
/// <remarks>
///     The numbering continues from the entries the file already holds, counted with <see cref="LogEntryParser" />.
///     A last line that a crash left without its line break is ended before the first new entry.
/// </remarks>
internal sealed class NumberedFileSink : ILogEventSink, IDisposable
{
	private readonly ITextFormatter _formatter;
	private readonly Lock _lock = new();
	private readonly Action<LogEntry>? _onEntry;
	private int _last;
	private StreamWriter? _writer;

	/// <summary>Opens the file for appending, creating it when it does not exist.</summary>
	/// <param name="path">The log file.</param>
	/// <param name="formatter">Writes an event as text that <see cref="LogEntryParser" /> understands.</param>
	/// <param name="onEntry">Called with each entry once it is in the file; an exception it throws is swallowed.</param>
	public NumberedFileSink(string path, ITextFormatter formatter, Action<LogEntry>? onEntry)
	{
		_formatter = formatter;
		_onEntry = onEntry;

		var torn = false;
		if (File.Exists(path))
		{
			using var existing = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
			using (var reader = new StreamReader(existing, leaveOpen: true))
			{
				_last = LogEntryParser.Parse(reader).Count;
			}

			if (existing.Length > 0)
			{
				existing.Seek(-1, SeekOrigin.End);
				torn = existing.ReadByte() != '\n';
			}
		}

		_writer = new StreamWriter(
			new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete),
			new UTF8Encoding(false));
		if (!torn) return;

		_writer.WriteLine();
		_writer.Flush();
	}

	/// <inheritdoc />
	public void Dispose()
	{
		lock (_lock)
		{
			_writer?.Dispose();
			_writer = null;
		}
	}

	/// <inheritdoc />
	public void Emit(LogEvent logEvent)
	{
		using var text = new StringWriter(CultureInfo.InvariantCulture);
		_formatter.Format(logEvent, text);
		var written = text.ToString();
		var entry = LogEntryParser.Parse(new StringReader(written)).FirstOrDefault();

		lock (_lock)
		{
			if (_writer is null) return;

			_writer.Write(written);
			_writer.Flush();
			if (entry is null) return;

			_last++;
			_onEntry?.Invoke(entry with { Number = _last });
		}
	}
}
