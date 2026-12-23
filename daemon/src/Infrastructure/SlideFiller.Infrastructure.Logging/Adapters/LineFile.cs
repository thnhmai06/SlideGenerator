/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Logging
 * File: LineFile.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Buffers;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace SlideFiller.Infrastructure.Logging.Adapters;

/// <summary>
///	 A file of JSON objects, one per line, each numbered from 1 without gaps. It is shared for reading, writing and
///	 deleting while it is open.
/// </summary>
internal sealed class LineFile : IDisposable
{
	private static readonly JsonWriterOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

	private readonly Action<Utf8JsonWriter, long, Exception> _failure;
	private readonly Lock _lock = new();
	private readonly Queue<(long Number, Action<long> Announce)> _pending = [];
	private bool _announcing;
	private long _last;
	private FileStream? _stream;

	/// <param name="path">The file; its folder is created.</param>
	/// <param name="failure">Writes the fields of the line that notes that a numbered line could not be announced.</param>
	public LineFile(string path, Action<Utf8JsonWriter, long, Exception> failure)
	{
		_failure = failure;
		path = Path.GetFullPath(path);
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		_stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite,
			FileShare.ReadWrite | FileShare.Delete, 0);

		// A crash can leave half a line behind, which would swallow the next one.
		var end = EndOfLine(_stream, _stream.Length);
		if (end < _stream.Length) _stream.SetLength(end);
		_last = LastNumber(_stream, end);
		_stream.Position = end;
	}

	public void Dispose()
	{
		lock (_lock)
		{
			_stream?.Dispose();
			_stream = null;
		}
	}

	/// <summary>Writes one line and then announces it. After disposal nothing happens.</summary>
	/// <param name="fields">Writes the properties that follow <c>number</c>.</param>
	/// <param name="announce">
	///	 Runs once the line can be read. Announcements keep the order of the file and never nest: a line written from
	///	 inside one is announced after it returns.
	/// </param>
	public void Append(Action<Utf8JsonWriter> fields, Action<long>? announce)
	{
		lock (_lock)
		{
			if (_stream is null) return;

			var number = Write(fields);
			if (announce is null) return;

			_pending.Enqueue((number, announce));
			if (_announcing) return;

			_announcing = true;
			try
			{
				while (_pending.TryDequeue(out var next))
					try
					{
						next.Announce(next.Number);
					}
					catch (Exception exception)
					{
						// The line is in the file already; the note is never announced, so nothing can loop.
						if (_stream is not null) Write(writer => _failure(writer, next.Number, exception));
					}
			}
			finally
			{
				_announcing = false;
			}
		}
	}

	private long Write(Action<Utf8JsonWriter> fields)
	{
		var number = _last + 1;
		var buffer = new ArrayBufferWriter<byte>();
		using (var writer = new Utf8JsonWriter(buffer, Json))
		{
			writer.WriteStartObject();
			writer.WriteNumber("number", number);
			fields(writer);
			writer.WriteEndObject();
		}

		buffer.Write("\n"u8);
		var start = _stream!.Position;
		try
		{
			_stream.Write(buffer.WrittenSpan);
		}
		catch (IOException)
		{
			// Half a line must not stay in front of the next one.
			_stream.SetLength(start);
			throw;
		}

		return _last = number;
	}

	/// <summary>The position after the last line break before <paramref name="before" />, 0 when there is none.</summary>
	private static long EndOfLine(FileStream stream, long before)
	{
		var chunk = new byte[4096];
		while (before > 0)
		{
			var size = (int)Math.Min(chunk.Length, before);
			stream.Position = before -= size;
			stream.ReadExactly(chunk, 0, size);
			var found = chunk.AsSpan(0, size).LastIndexOf((byte)'\n');
			if (found >= 0) return before + found + 1;
		}

		return 0;
	}

	private static long LastNumber(FileStream stream, long end)
	{
		while (end > 0)
		{
			var start = EndOfLine(stream, end - 1);
			var line = new byte[end - start];
			stream.Position = start;
			stream.ReadExactly(line);
			try
			{
				using var json = JsonDocument.Parse(line);
				return json.RootElement.GetProperty("number").GetInt64();
			}
			catch (Exception exception) when (exception is JsonException or KeyNotFoundException
												  or InvalidOperationException or FormatException)
			{
				// A damaged line must not make the whole log impossible to open.
				end = start;
			}
		}

		return 0;
	}
}
