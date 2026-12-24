/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Logging.Tests
 * File: RunLogTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using SlideFiller.Application.Logging.Models;
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Infrastructure.Logging.Services;
using SlideFiller.Shared;
using Xunit;

namespace SlideFiller.Infrastructure.Logging.Tests.Unit;

/// <summary>
///	 Tests of the log of a run, on real files.
/// </summary>
public sealed class RunLogTests : IDisposable
{
	private readonly RunLogFactory _factory = new((writer, content) =>
	{
		writer.WriteStartObject();
		writer.WriteString("type", content.GetType().Name);
		if (content is Noted noted) writer.WriteString("text", noted.Text);
		writer.WriteEndObject();
	}, TimeProvider.System);

	private readonly string _path = Path.Combine(Path.GetTempPath(), $"run-{Guid.NewGuid():N}", "run.log");

	/// <inheritdoc />
	public void Dispose()
	{
		var folder = Path.GetDirectoryName(_path)!;
		if (Directory.Exists(folder)) Directory.Delete(folder, true);
	}

	/// <summary>A line holds its fields in the fixed order, and <c>at</c> keeps numbers as numbers.</summary>
	[Fact]
	public void Write_Content_IsOneJsonLineWithAllFields()
	{
		var seen = new List<LogLine>();
		using (var log = _factory.Open(_path, null, seen.Add))
		{
			log.At("file", 3, 2).At("slide", "a b").Write(LogLevel.Warning, new Noted("hi"));
		}

		var bytes = File.ReadAllBytes(_path);
		bytes[0].Should().Be((byte)'{', "there is no byte order mark");
		bytes[^1].Should().Be((byte)'\n');
		var line = Lines().Should().ContainSingle().Subject;
		line.EnumerateObject().Select(p => p.Name).Should()
			.Equal("number", "timestamp", "level", "at", "attempt", "content", "message", "error");
		line.GetProperty("number").GetInt64().Should().Be(1);
		line.GetProperty("level").GetString().Should().Be("Warning");
		line.GetProperty("at").GetRawText().Should().Be("""{"file":3,"slide":"a b"}""");
		line.GetProperty("attempt").GetInt32().Should().Be(2);
		line.GetProperty("content").GetRawText().Should().Be("""{"type":"Noted","text":"hi"}""");
		line.GetProperty("message").GetString().Should().Be("noted hi");
		line.GetProperty("error").ValueKind.Should().Be(JsonValueKind.Null);
		seen.Should().ContainSingle().Which.Should().BeEquivalentTo(new
		{
			Number = 1L, Level = LogLevel.Warning, Attempt = 2, Content = new Noted("hi"), Message = "noted hi"
		});
	}

	/// <summary>A problem is content, and a technical line has none; both can carry an exception.</summary>
	[Fact]
	public void Write_ProblemAndText_CarryContentOnlyForTheProblem()
	{
		using (var log = _factory.Open(_path, null, _ => { }))
		{
			log.Write(LogLevel.Error, new Broken(), new IOException("disk"));
			log.Write(LogLevel.Error, "gave up", new InvalidOperationException("why"));
		}

		var lines = Lines();
		lines[0].GetProperty("content").GetProperty("type").GetString().Should().Be("Broken");
		lines[0].GetProperty("message").GetString().Should().Be("it broke");
		lines[0].GetProperty("error").GetString().Should().Contain("System.IO.IOException: disk");
		lines[1].GetProperty("content").ValueKind.Should().Be(JsonValueKind.Null);
		lines[1].GetProperty("at").GetRawText().Should().Be("{}");
		lines[1].GetProperty("attempt").GetInt32().Should().Be(1);
		lines[1].GetProperty("error").GetString().Should().Contain("why");
	}

	/// <summary>The file keeps every level; only Information and higher are announced.</summary>
	[Fact]
	public void Write_BelowInformation_IsInTheFileButNotAnnounced()
	{
		var seen = new List<LogLine>();
		using (var log = _factory.Open(_path, null, seen.Add))
		{
			log.Write(LogLevel.Trace, "a");
			log.Write(LogLevel.Debug, "b");
			log.Write(LogLevel.Information, "c");
		}

		Lines().Should().HaveCount(3);
		seen.Should().ContainSingle().Which.Number.Should().Be(3);
	}

	/// <summary>Whatever a name or a cell contains, a line stays one valid JSON object.</summary>
	[Theory]
	[InlineData("two\r\nlines\u2028more")]
	[InlineData("\"quoted\" \\ {brace}")]
	[InlineData("Điểm học kỳ 😀")]
	[InlineData("lone \ud800 surrogate \udc00")]
	[InlineData("\0\u0001")]
	public void Write_AnyText_StaysOneValidLine(string text)
	{
		using (var log = _factory.Open(_path, null, _ => { }))
		{
			log.At(text, text).Write(LogLevel.Information, new Noted(text));
			log.Write(LogLevel.Information, text, new IOException(text));
		}

		var lines = Lines();
		lines.Should().HaveCount(2);
		if (!text.Contains('\ud800')) lines[1].GetProperty("message").GetString().Should().Be(text);
	}

	/// <summary>Vietnamese is written as it is.</summary>
	[Fact]
	public void Write_Vietnamese_StaysReadable()
	{
		using (var log = _factory.Open(_path, null, _ => { }))
		{
			log.Write(LogLevel.Information, "Điểm học kỳ");
		}

		File.ReadAllText(_path).Should().Contain("Điểm học kỳ");
	}

	/// <summary>Numbering goes on when the file is opened again.</summary>
	[Fact]
	public void Open_ExistingFile_ContinuesNumbering()
	{
		using (var log = _factory.Open(_path, null, _ => { }))
		{
			log.Write(LogLevel.Information, new string('x', 10_000));
			log.Write(LogLevel.Information, new string('y', 10_000));
		}

		using (var log = _factory.Open(_path, null, _ => { }))
		{
			log.Write(LogLevel.Information, "three");
		}

		Numbers().Should().Equal(1, 2, 3);
	}

	/// <summary>A crash may cut the last line anywhere; it is removed and its number is used again.</summary>
	[Fact]
	public void Open_LastLineCutAtAnyByte_DropsItAndGoesOn()
	{
		using (var log = _factory.Open(_path, null, _ => { }))
		{
			log.Write(LogLevel.Information, "Điểm 😀 one");
			log.Write(LogLevel.Information, "Điểm 😀 two");
		}

		var whole = File.ReadAllBytes(_path);
		var first = Array.IndexOf(whole, (byte)'\n') + 1;
		foreach (var (from, to, numbers) in new[] { (0, first, new long[] { 1 }), (first, whole.Length, [1, 2]) })
			for (var length = from; length < to; length++)
			{
				File.WriteAllBytes(_path, whole[..length]);
				using (var log = _factory.Open(_path, null, _ => { }))
				{
					log.Write(LogLevel.Information, "after");
				}

				Numbers().Should().Equal(numbers, "the file was cut after {0} bytes", length);
				Lines()[^1].GetProperty("message").GetString().Should().Be("after");
			}
	}

	/// <summary>A damaged complete line does not stop the log from being opened.</summary>
	[Fact]
	public void Open_DamagedLastLine_NumbersAfterTheLastReadableOne()
	{
		using (var log = _factory.Open(_path, null, _ => { }))
		{
			log.Write(LogLevel.Information, "one");
		}

		File.AppendAllText(_path, "\0\0\0\n");
		var seen = new List<LogLine>();
		using (var log = _factory.Open(_path, null, seen.Add))
		{
			log.Write(LogLevel.Information, "two");
		}

		seen.Should().ContainSingle().Which.Number.Should().Be(2);
	}

	/// <summary>A reader may hold the file open while lines are written and while the run is deleted.</summary>
	[Fact]
	public void Write_ReaderHoldsTheFile_SeesAnnouncedLinesAndDoesNotBlockDeletion()
	{
		FileStream? reader = null;
		var readable = new List<bool>();
		using var log = _factory.Open(_path, null, line => readable.Add(ReadShared().Count == line.Number));
		reader = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
		using (reader)
		{
			log.Write(LogLevel.Information, "one");
			log.Write(LogLevel.Information, "two");
			File.Delete(_path);
			log.Write(LogLevel.Information, "three");

			new StreamReader(reader).ReadToEnd().Should().Contain("three");
		}

		readable.Take(2).Should().Equal(true, true);
	}

	/// <summary>A callback that writes is not entered again, and announcements keep the order of the file.</summary>
	[Fact]
	public void Write_CallbackThatWrites_IsNeverReenteredAndKeepsTheOrder()
	{
		var seen = new List<long>();
		var depth = 0;
		var deepest = 0;
		IRunLog? log = null;
		using (log = _factory.Open(_path, null, line =>
			   {
				   deepest = Math.Max(deepest, ++depth);
				   seen.Add(line.Number);
				   if (line.Number < 4) log!.Write(LogLevel.Information, "again");
				   depth--;
			   }))
		{
			log.Write(LogLevel.Information, "start");
		}

		deepest.Should().Be(1);
		seen.Should().Equal(1, 2, 3, 4);
		Numbers().Should().Equal(1, 2, 3, 4);
	}

	/// <summary>A callback that throws loses nothing; the file notes it.</summary>
	[Fact]
	public void Write_ThrowingCallback_KeepsWritingAndNotesItInTheFileOnly()
	{
		var seen = new List<long>();
		using (var log = _factory.Open(_path, null, line =>
			   {
				   seen.Add(line.Number);
				   throw new InvalidOperationException("boom");
			   }))
		{
			log.Write(LogLevel.Information, "one");
			log.Write(LogLevel.Information, "two");
		}

		seen.Should().Equal(1, 3);
		var lines = Lines();
		lines.Select(l => l.GetProperty("message").GetString()).Should()
			.Equal("one", "Could not announce entry 1", "two", "Could not announce entry 3");
		lines[1].GetProperty("error").GetString().Should().Contain("boom");
		Numbers().Should().Equal(1, 2, 3, 4);
	}

	/// <summary>Many threads at once leave whole lines, numbered without gaps, announced in the order of the file.</summary>
	[Fact]
	public async Task Write_EightThreads_NumbersHaveNoGapsAndFollowTheFile()
	{
		var seen = new List<long>();
		using (var log = _factory.Open(_path, null, line => seen.Add(line.Number)))
		{
			using var start = new Barrier(8);
			await Task.WhenAll(Enumerable.Range(0, 8).Select(writer => Task.Factory.StartNew(() =>
			{
				start.SignalAndWait();
				for (var i = 0; i < 200; i++) log.At("file", writer).Write(LogLevel.Information, $"{i}");
			}, TaskCreationOptions.LongRunning)));
		}

		var expected = Enumerable.Range(1, 1600).Select(i => (long)i).ToList();
		Numbers().Should().Equal(expected);
		seen.Should().Equal(expected);
	}

	/// <summary>A write after the log was closed is dropped.</summary>
	[Fact]
	public void Write_AfterDispose_IsDropped()
	{
		var log = _factory.Open(_path, null, _ => { });
		log.Dispose();

		log.Write(LogLevel.Information, "late");

		File.ReadAllBytes(_path).Should().BeEmpty();
	}

	/// <summary>A line that cannot be written is lost without disturbing the caller, and leaves no gap.</summary>
	[Fact]
	public void Write_DiskRefuses_CallerGoesOnAndNumbersHaveNoGap()
	{
		var full = true;
		var factory = new RunLogFactory((writer, _) =>
		{
			if (full) throw new IOException("No space left on device");
			writer.WriteNullValue();
		}, TimeProvider.System);
		using (var log = factory.Open(_path, null, _ => { }))
		{
			log.Write(LogLevel.Information, new Noted("lost"));
			full = false;
			log.Write(LogLevel.Information, new Noted("kept"));
		}

		Numbers().Should().Equal(1);
	}

	private List<JsonElement> ReadShared()
	{
		using var stream = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
		return Parse(new StreamReader(stream).ReadToEnd());
	}

	private List<JsonElement> Lines()
	{
		return Parse(File.ReadAllText(_path));
	}

	private static List<JsonElement> Parse(string text)
	{
		text.Should().EndWith("\n");
		return [.. text[..^1].Split('\n').Select(line => JsonElement.Parse(line))];
	}

	private IEnumerable<long> Numbers()
	{
		return Lines().Select(line => line.GetProperty("number").GetInt64());
	}

	private sealed record Noted(string Text) : LogContent
	{
		public override string Message => $"noted {Text}";
	}

	private sealed record Broken : Problem
	{
		public override string Message => "it broke";
	}
}
