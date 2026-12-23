/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Logging.Tests
 * File: SystemLogTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using Microsoft.Extensions.Logging;
using Serilog;
using SlideFiller.Application.Logging.Models;
using SlideFiller.Infrastructure.Logging.Adapters;
using SlideFiller.Infrastructure.Logging.Services;
using Xunit;

namespace SlideFiller.Infrastructure.Logging.Tests.Unit;

/// <summary>
///	 Tests of the daemon's own log: a real Serilog logger writing through the sink.
/// </summary>
public sealed class SystemLogTests : IDisposable
{
	private readonly string _path = Path.Combine(Path.GetTempPath(), $"system-{Guid.NewGuid():N}.log");
	private readonly SystemLogReader _reader = new();

	/// <inheritdoc />
	public void Dispose()
	{
		if (File.Exists(_path)) File.Delete(_path);
	}

	/// <summary>Each event is one line that reads back as it was announced.</summary>
	[Fact]
	public void Emit_Events_ReadBackAsAnnounced()
	{
		var seen = new List<SystemLine>();
		using (var log = Logger(seen.Add))
		{
			log.Information("opened {Name}\nnext", "a.xlsx");
			log.Error(new IOException("disk", new InvalidOperationException("inner")), "failed");
		}

		File.ReadLines(_path).First().Should().StartWith("{\"number\":1,\"timestamp\":\"")
			.And.EndWith("\"level\":\"Information\",\"message\":\"opened a.xlsx\\nnext\",\"error\":null}");
		var lines = _reader.ReadAll(_path);
		lines.Should().Equal(seen);
		lines[1].Level.Should().Be(LogLevel.Error);
		lines[1].Error.Should().Contain("System.IO.IOException: disk").And.Contain("inner");
	}

	/// <summary>The file keeps every level the logger lets through; only Information and higher are announced.</summary>
	[Fact]
	public void Emit_Debug_IsInTheFileButNotAnnounced()
	{
		var seen = new List<SystemLine>();
		using (var log = Logger(seen.Add))
		{
			log.Debug("detail");
			log.Fatal("end");
		}

		_reader.ReadAll(_path).Select(l => l.Level).Should().Equal(LogLevel.Debug, LogLevel.Critical);
		seen.Should().ContainSingle().Which.Number.Should().Be(2);
	}

	/// <summary>A callback that logs is not entered again; one that throws loses nothing.</summary>
	[Fact]
	public void Emit_CallbackThatLogsAndThrows_NeverNestsAndNotesTheFailure()
	{
		var seen = new List<long>();
		var depth = 0;
		var deepest = 0;
		Serilog.Core.Logger? log = null;
		using (log = Logger(line =>
			   {
				   deepest = Math.Max(deepest, ++depth);
				   seen.Add(line.Number);
				   try
				   {
					   if (line.Number != 1) return;
					   log!.Information("from inside");
					   throw new InvalidOperationException("boom");
				   }
				   finally
				   {
					   depth--;
				   }
			   }))
		{
			log.Information("start");
		}

		deepest.Should().Be(1);
		seen.Should().Equal(1, 2);
		_reader.ReadAll(_path).Select(l => l.Message).Should()
			.Equal("start", "from inside", "Could not announce entry 1");
	}

	/// <summary>A line without its end is not read, and a missing file has no lines.</summary>
	[Fact]
	public void ReadAll_UnfinishedLine_IsIgnored()
	{
		_reader.ReadAll(_path).Should().BeEmpty();
		using (var log = Logger(_ => { }))
		{
			log.Information("whole");
		}

		File.AppendAllText(_path, "{\"number\":2,");

		_reader.ReadAll(_path).Should().ContainSingle().Which.Message.Should().Be("whole");
	}

	private Serilog.Core.Logger Logger(Action<SystemLine> written)
	{
		return new LoggerConfiguration().MinimumLevel.Verbose()
			.WriteTo.Sink(new SystemLogSink(_path, written)).CreateLogger();
	}
}
