/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Logging.Tests
 * File: NumberedLogTests.cs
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
using SlideFiller.Infrastructure.Logging.Services;
using Xunit;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace SlideFiller.Infrastructure.Logging.Tests.Unit;

/// <summary>Tests of the numbered entries that the file logger writes, announces and reads back.</summary>
public sealed class NumberedLogTests : IDisposable
{
	private static readonly string[] Scopes = ["Workflow", "Job", "Row"];
	private readonly SerilogFileLoggerFactory _factory = new(() => new LoggerConfiguration().Enrich.FromLogContext());
	private readonly string _path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.log");
	private readonly LogFileReader _reader = new();

	/// <inheritdoc />
	public void Dispose()
	{
		if (File.Exists(_path)) File.Delete(_path);
	}

	/// <summary>The numbers keep counting when the file is closed and opened again, as after a pause or a restart.</summary>
	[Fact]
	public void CreateFile_ReopenedFile_ContinuesNumbering()
	{
		var seen = new List<LogEntry>();
		for (var round = 0; round < 2; round++)
		{
			using var factory = _factory.CreateFile(_path, Scopes, seen.Add);
			var logger = factory.CreateLogger("t");
			logger.LogInformation("a");
			logger.LogInformation("b");
		}

		seen.Select(e => e.Number).Should().Equal(1, 2, 3, 4);
		_reader.ReadAll(_path).Select(e => e.Number).Should().Equal(1, 2, 3, 4);
	}

	/// <summary>A message with line breaks stays one entry and cannot forge another.</summary>
	[Fact]
	public void CreateFile_MultiLineMessage_IsOneEntry()
	{
		var seen = new List<LogEntry>();
		using (var factory = _factory.CreateFile(_path, Scopes, seen.Add))
		{
			factory.CreateLogger("t").LogInformation("first\n[2026-01-01 00:00:00.000 +00:00] [t/] ERR: forged");
			factory.CreateLogger("t").LogInformation("second");
		}

		var read = _reader.ReadAll(_path);
		read.Select(e => e.Number).Should().Equal(1, 2);
		read[0].Level.Should().Be(LogLevel.Information);
		read[0].Message.Should().StartWith("first").And.Contain("forged");
		seen.Should().BeEquivalentTo(read);
	}

	/// <summary>A text value appears in the message as it is, without quotes around it.</summary>
	[Fact]
	public void CreateFile_TextValue_IsWrittenWithoutQuotes()
	{
		using (var factory = _factory.CreateFile(_path, Scopes))
		{
			factory.CreateLogger("t").LogInformation("Workflow {Name} {Ended}", "sales", "paused");
		}

		_reader.ReadAll(_path).Single().Message.Should().Be("Workflow sales paused");
	}

	/// <summary>The exception detail comes back in <see cref="LogEntry.Error" />, on the event and from the file.</summary>
	[Fact]
	public void CreateFile_LoggedException_RoundTripsInError()
	{
		var seen = new List<LogEntry>();
		using (var factory = _factory.CreateFile(_path, Scopes, seen.Add))
		{
			factory.CreateLogger("t").LogError(new InvalidOperationException("disk\nfull"), "save failed");
			factory.CreateLogger("t").LogInformation("after");
		}

		var read = _reader.ReadAll(_path);
		read.Should().HaveCount(2);
		read[0].Level.Should().Be(LogLevel.Error);
		read[0].Error.Should().Contain("InvalidOperationException").And.Contain("disk full");
		read[1].Error.Should().BeNull();
		seen.Should().BeEquivalentTo(read);
	}

	/// <summary>The second and third scope levels are the job and the row.</summary>
	[Fact]
	public void CreateFile_Scopes_FillJobAndRow()
	{
		var seen = new List<LogEntry>();
		using (var factory = _factory.CreateFile(_path, Scopes, seen.Add))
		{
			var logger = factory.CreateLogger("t");
			logger.LogInformation("workflow");
			using (logger.BeginScope(new Dictionary<string, object> { ["Workflow"] = "w", ["Job"] = 3 }))
			{
				logger.LogWarning("job");
				using (logger.BeginScope(new Dictionary<string, object> { ["Row"] = 12 }))
				{
					logger.LogInformation("row");
				}
			}
		}

		seen.Select(e => (e.Job, e.Row)).Should().Equal((null, null), (3, null), (3, 12));
		_reader.ReadAll(_path).Select(e => (e.Job, e.Row)).Should().Equal((null, null), (3, null), (3, 12));
	}

	/// <summary>A last line cut by a crash does not swallow the first new entry.</summary>
	[Fact]
	public void CreateFile_TornLastLine_NewEntryStaysSeparate()
	{
		File.WriteAllText(_path, "[2026-01-01 00:00:00.000 +00:00] [t/] INF: whole\n[2026-01-01 00:00:01.000 +00:0");
		var seen = new List<LogEntry>();
		using (var factory = _factory.CreateFile(_path, Scopes, seen.Add))
		{
			factory.CreateLogger("t").LogInformation("new");
		}

		seen.Single().Number.Should().Be(2);
		var read = _reader.ReadAll(_path);
		read.Select(e => e.Message).Should().Equal("whole", "new");
		read.Select(e => e.Number).Should().Equal(1, 2);
	}

	/// <summary>
	///     A callback that throws loses neither the line nor the later ones; a line that tells so goes to the file
	///     only, so a client sees a gap in the numbers and nothing is announced about it.
	/// </summary>
	[Fact]
	public void CreateFile_ThrowingCallback_KeepsWritingAndNotesItInTheFileOnly()
	{
		var seen = new List<LogEntry>();
		using (var factory = _factory.CreateFile(_path, Scopes, entry =>
		       {
			       seen.Add(entry);
			       throw new InvalidOperationException("boom");
		       }))
		{
			factory.CreateLogger("t").LogInformation("a");
			factory.CreateLogger("t").LogInformation("b");
		}

		var read = _reader.ReadAll(_path);
		read.Select(e => e.Message).Should()
			.Equal("a", "Could not announce entry 1", "b", "Could not announce entry 3");
		read[1].Level.Should().Be(LogLevel.Error);
		read[1].Error.Should().Contain("boom");
		seen.Select(e => e.Number).Should().Equal(1, 3);
	}

	/// <summary>A callback that logs does not nest: its line is written at once and announced after the callback.</summary>
	[Fact]
	public void CreateFile_CallbackThatLogs_IsNeverReenteredAndKeepsTheOrder()
	{
		var calls = new List<string>();
		ILogger? logger = null;
		using (var factory = _factory.CreateFile(_path, Scopes, entry =>
		       {
			       calls.Add($"enter {entry.Number}");
			       if (entry.Number == 1) logger!.LogWarning("from the callback");
			       calls.Add($"exit {entry.Number}");
		       }))
		{
			logger = factory.CreateLogger("t");
			logger.LogInformation("first");
		}

		calls.Should().Equal("enter 1", "exit 1", "enter 2", "exit 2");
		_reader.ReadAll(_path).Select(e => e.Message).Should().Equal("first", "from the callback");
	}

	/// <summary>
	///     Events arrive in file order from concurrent writers, and an entry is already readable when it is announced.
	/// </summary>
	[Fact]
	public async Task CreateFile_ConcurrentWriters_EventsFollowTheFile()
	{
		var seen = new List<LogEntry>();
		var readable = true;
		using (var factory = _factory.CreateFile(_path, Scopes, entry =>
		       {
			       seen.Add(entry);
			       readable &= _reader.ReadAll(_path).Any(e => e.Number == entry.Number && e.Message == entry.Message);
		       }))
		{
			var logger = factory.CreateLogger("t");
			await Task.WhenAll(Enumerable.Range(0, 4).Select(t => Task.Run(() =>
			{
				for (var i = 0; i < 25; i++) logger.LogInformation("{T}-{I}", t, i);
			})));
		}

		readable.Should().BeTrue();
		seen.Select(e => e.Number).Should().Equal(Enumerable.Range(1, 100));
		_reader.ReadAll(_path).Select(e => e.Message).Should().Equal(seen.Select(e => e.Message));
	}
}