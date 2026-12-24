/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents.Tests
 * File: ZipDirectoryTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.IO.Compression;
using System.Text;
using FluentAssertions;
using SlideFiller.Infrastructure.Documents.Adapters.Presentations;
using Xunit;

namespace SlideFiller.Infrastructure.Documents.Tests.Unit;

/// <summary>The directory of a zip that is written entry by entry, read back by the one of .NET.</summary>
public sealed class ZipDirectoryTests
{
	/// <summary>A zip holds more than 65,534 entries only as Zip64.</summary>
	/// <param name="count">How many entries there are.</param>
	[Theory]
	[InlineData(0)]
	[InlineData(3)]
	[InlineData(65_534)]
	[InlineData(65_535)]
	[InlineData(65_600)]
	public void Write_ManyEntries_CanBeRead(int count)
	{
		using var zip = new MemoryStream();
		var items = Enumerable.Range(0, count)
			.Select(i => ZipDirectory.Add(zip, $"a/{i}.png", new MemoryStream(BitConverter.GetBytes(i)))).ToList();
		ZipDirectory.Write(zip, items);

		ShouldRead(zip, items);
	}

	/// <summary>An entry past 4 GB, and a directory past it, are found again.</summary>
	[Theory]
	[InlineData(uint.MaxValue - 40L)]
	[InlineData(uint.MaxValue)]
	[InlineData(5_000_000_000L)]
	public void Write_PastFourGigabytes_CanBeRead(long gap)
	{
		using var zip = new GappedStream(1000, gap);
		var items = new List<ZipItem> { ZipDirectory.Add(zip, "first.png", new MemoryStream([1, 2, 3])) };
		zip.Position = gap;
		items.Add(ZipDirectory.Add(zip, "second.png", new MemoryStream([4, 5, 6])));
		ZipDirectory.Write(zip, items);

		ShouldRead(zip, items);
	}

	/// <summary>Entries that .NET packed are copied as they are.</summary>
	[Fact]
	public void Copy_FromAnotherZip_KeepsTheContent()
	{
		using var source = new MemoryStream();
		using (var archive = new ZipArchive(source, ZipArchiveMode.Create, true))
		{
			archive.Comment = "with a comment";
			using var entry = archive.CreateEntry("ä.xml").Open();
			entry.Write(Encoding.UTF8.GetBytes(new string('x', 200_000)));
		}

		using var zip = new MemoryStream();
		var items = ZipDirectory.Read(source).Items.Select(item => ZipDirectory.Copy(source, item, zip)).ToList();
		ZipDirectory.Write(zip, items);

		using var read = new ZipArchive(zip, ZipArchiveMode.Read, true);
		using var reader = new StreamReader(read.GetEntry("ä.xml")!.Open());
		reader.ReadToEnd().Should().Be(new string('x', 200_000));
	}

	/// <summary>Bytes that are no whole zip are refused.</summary>
	[Fact]
	public void Read_CutOffAnywhere_Throws()
	{
		using var zip = new MemoryStream();
		ZipDirectory.Write(zip, [ZipDirectory.Add(zip, "a.png", new MemoryStream([1, 2, 3]))]);
		var bytes = zip.ToArray();

		for (var length = 0; length < bytes.Length; length++)
			new Action(() => ZipDirectory.Read(new MemoryStream(bytes, 0, length))).Should().Throw<InvalidDataException>();
	}

	// By .NET, which checks the CRC, and by our own reader.
	private static void ShouldRead(Stream zip, List<ZipItem> items)
	{
		ZipDirectory.Read(zip).Items.Should().BeEquivalentTo(items, options => options.WithStrictOrdering());
		using var archive = new ZipArchive(zip, ZipArchiveMode.Read, true);
		archive.Entries.Should().HaveCount(items.Count);
		foreach (var item in items.Take(1).Concat(items.TakeLast(1)))
		{
			using var content = archive.GetEntry(item.Name)!.Open();
			var bytes = new MemoryStream();
			content.CopyTo(bytes);
			bytes.Length.Should().Be(item.Length);
			archive.GetEntry(item.Name)!.Crc32.Should().Be(item.Crc);
		}
	}

	/// <summary>Holds only its two ends, so that a stream of gigabytes takes none.</summary>
	private sealed class GappedStream(int head, long tail) : Stream
	{
		private readonly byte[] _head = new byte[head];
		private readonly MemoryStream _tail = new();

		public override bool CanRead => true;
		public override bool CanSeek => true;
		public override bool CanWrite => true;
		public override long Length => tail + _tail.Length;
		public override long Position { get; set; }

		public override void Flush()
		{
		}

		public override int Read(byte[] buffer, int offset, int count)
		{
			var read = 0;
			if (Position >= tail)
			{
				_tail.Position = Position - tail;
				read = _tail.Read(buffer, offset, count);
			}
			else
			{
				for (; read < count && Position + read < tail; read++)
					buffer[offset + read] = Position + read < head ? _head[Position + read] : (byte)0;
			}

			Position += read;
			return read;
		}

		public override void Write(byte[] buffer, int offset, int count)
		{
			if (Position >= tail)
			{
				_tail.Position = Position - tail;
				_tail.Write(buffer, offset, count);
			}
			else
			{
				buffer.AsSpan(offset, count).CopyTo(_head.AsSpan((int)Position));
			}

			Position += count;
		}

		public override long Seek(long offset, SeekOrigin origin)
		{
			return Position = offset + origin switch
			{
				SeekOrigin.Begin => 0,
				SeekOrigin.Current => Position,
				_ => Length
			};
		}

		public override void SetLength(long value)
		{
			throw new NotSupportedException();
		}
	}
}
