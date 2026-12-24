/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents
 * File: ZipDirectory.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace SlideFiller.Infrastructure.Documents.Adapters.Presentations;

/// <summary>An entry of a zip.</summary>
/// <param name="Name">The full name.</param>
/// <param name="Method">How it is packed: 0 for stored as it is, 8 for deflated.</param>
/// <param name="Crc">The CRC-32 of the content.</param>
/// <param name="Packed">The bytes it takes in the zip.</param>
/// <param name="Length">The bytes of its content.</param>
/// <param name="Offset">Where it begins in the zip.</param>
/// <param name="Header">Its record in the directory, as it is written.</param>
internal sealed record ZipItem(string Name, ushort Method, uint Crc, long Packed, long Length, long Offset, byte[] Header);

/// <summary>
///     Reads the directory of a zip and appends entries, which <see cref="ZipArchive" /> does not do without holding
///     them in memory.
/// </summary>
internal static class ZipDirectory
{
	/// <summary>The method of an entry that is stored as it is.</summary>
	public const ushort Stored = 0;

	private const int LocalSize = 30;
	private const int CentralSize = 46;
	private const int EndSize = 22;
	private const int LocatorSize = 20;
	private const int End64Size = 56;
	private const uint LocalSignature = 0x04034b50;
	private const uint CentralSignature = 0x02014b50;
	private const uint EndSignature = 0x06054b50;
	private const uint LocatorSignature = 0x07064b50;
	private const uint End64Signature = 0x06064b50;
	private static readonly uint[] CrcTable = [.. Enumerable.Range(0, 256).Select(CrcOf)];

	/// <summary>Reads the entries of a zip and where its directory begins.</summary>
	/// <exception cref="InvalidDataException">The stream is not a whole zip.</exception>
	public static (List<ZipItem> Items, long Start) Read(Stream zip)
	{
		var (start, size, count) = FindDirectory(zip);
		if (start < 0 || size < 0 || start + size > zip.Length || size > Array.MaxLength)
			throw new InvalidDataException("The zip directory is not in the file.");

		var bytes = ReadAt(zip, start, (int)size);
		var items = new List<ZipItem>();
		for (var at = 0; items.Count < count;)
		{
			if (at + CentralSize > bytes.Length || U32(bytes, at) != CentralSignature)
				throw new InvalidDataException("The zip directory is damaged.");
			int name = U16(bytes, at + 28), extra = U16(bytes, at + 30), comment = U16(bytes, at + 32);
			var next = at + CentralSize + name + extra + comment;
			if (next > bytes.Length) throw new InvalidDataException("The zip directory is damaged.");

			long packed = U32(bytes, at + 20), length = U32(bytes, at + 24), offset = U32(bytes, at + 42);
			ReadLongSizes(bytes.AsSpan(at + CentralSize + name, extra), ref length, ref packed, ref offset);
			items.Add(new ZipItem(Encoding.UTF8.GetString(bytes, at + CentralSize, name), U16(bytes, at + 10),
				U32(bytes, at + 16), packed, length, offset, bytes[at..next]));
			at = next;
		}

		return (items, start);
	}

	/// <summary>Reads the content of a small entry.</summary>
	public static Stream Open(Stream zip, ZipItem item)
	{
		var packed = new MemoryStream(ReadAt(zip, FindContent(zip, item), checked((int)item.Packed)));
		return item.Method == Stored ? packed : new DeflateStream(packed, CompressionMode.Decompress);
	}

	/// <summary>Appends an entry of another zip as it is packed there.</summary>
	public static ZipItem Copy(Stream source, ZipItem item, Stream zip)
	{
		var offset = zip.Position;
		WriteLocal(zip, item.Name, item.Method, item.Crc, item.Packed, item.Length);
		source.Position = FindContent(source, item);
		var buffer = new byte[81920];
		for (var left = item.Packed; left > 0;)
		{
			var read = (int)Math.Min(left, buffer.Length);
			source.ReadExactly(buffer, 0, read);
			zip.Write(buffer, 0, read);
			left -= read;
		}

		return Describe(item.Name, item.Method, item.Crc, item.Packed, item.Length, offset);
	}

	/// <summary>Appends an entry that is stored as it is.</summary>
	public static ZipItem Add(Stream zip, string name, Stream content)
	{
		var offset = zip.Position;
		WriteLocal(zip, name, Stored, 0, 0, 0);
		var buffer = new byte[81920];
		var crc = uint.MaxValue;
		long length = 0;
		int read;
		while ((read = content.Read(buffer)) > 0)
		{
			foreach (var value in buffer.AsSpan(0, read)) crc = CrcTable[(byte)(crc ^ value)] ^ (crc >> 8);
			zip.Write(buffer, 0, read);
			length += read;
		}

		// Known only now.
		crc = ~crc;
		var end = zip.Position;
		zip.Position = offset;
		WriteLocal(zip, name, Stored, crc, length, length);
		zip.Position = end;
		return Describe(name, Stored, crc, length, length, offset);
	}

	/// <summary>Ends a zip with its directory.</summary>
	public static void Write(Stream zip, IReadOnlyCollection<ZipItem> items)
	{
		var start = zip.Position;
		foreach (var item in items) zip.Write(item.Header);
		var end = zip.Position;
		var size = end - start;

		if (items.Count >= ushort.MaxValue || start >= uint.MaxValue || size >= uint.MaxValue)
		{
			var long64 = new byte[End64Size + LocatorSize];
			Put32(long64, 0, End64Signature);
			Put64(long64, 4, End64Size - 12);
			Put16(long64, 12, 45);
			Put16(long64, 14, 45);
			Put64(long64, 24, items.Count);
			Put64(long64, 32, items.Count);
			Put64(long64, 40, size);
			Put64(long64, 48, start);
			Put32(long64, End64Size, LocatorSignature);
			Put64(long64, End64Size + 8, end);
			Put32(long64, End64Size + 16, 1);
			zip.Write(long64);
		}

		var record = new byte[EndSize];
		Put32(record, 0, EndSignature);
		Put16(record, 8, Math.Min(items.Count, ushort.MaxValue));
		Put16(record, 10, Math.Min(items.Count, ushort.MaxValue));
		Put32(record, 12, (uint)Math.Min(size, uint.MaxValue));
		Put32(record, 16, (uint)Math.Min(start, uint.MaxValue));
		zip.Write(record);
	}

	private static (long Start, long Size, long Count) FindDirectory(Stream zip)
	{
		// A comment of up to 65,535 bytes may follow the end record.
		var from = Math.Max(0, zip.Length - EndSize - ushort.MaxValue);
		var tail = ReadAt(zip, from, (int)(zip.Length - from));
		for (var at = tail.Length - EndSize; at >= 0; at--)
		{
			if (U32(tail, at) != EndSignature || at + EndSize + U16(tail, at + 20) != tail.Length) continue;

			long count = U16(tail, at + 10), size = U32(tail, at + 12), start = U32(tail, at + 16);
			if (count != ushort.MaxValue && size != uint.MaxValue && start != uint.MaxValue) return (start, size, count);

			var locator = from + at - LocatorSize;
			if (locator < 0) return (start, size, count);
			var found = ReadAt(zip, locator, LocatorSize);
			if (U32(found, 0) != LocatorSignature) return (start, size, count);
			var end = ReadAt(zip, I64(found, 8), End64Size);
			if (U32(end, 0) != End64Signature) throw new InvalidDataException("The Zip64 end record is missing.");
			return (I64(end, 48), I64(end, 40), I64(end, 32));
		}

		throw new InvalidDataException("The zip has no end record.");
	}

	// The Zip64 field holds only what did not fit into the record, in this order.
	private static void ReadLongSizes(ReadOnlySpan<byte> extra, ref long length, ref long packed, ref long offset)
	{
		while (extra.Length >= 4)
		{
			var id = BinaryPrimitives.ReadUInt16LittleEndian(extra);
			int size = BinaryPrimitives.ReadUInt16LittleEndian(extra[2..]);
			extra = extra[4..];
			if (size > extra.Length) return;
			if (id == 1)
			{
				var field = extra[..size];
				Take(ref field, ref length);
				Take(ref field, ref packed);
				Take(ref field, ref offset);
				return;
			}

			extra = extra[size..];
		}
	}

	private static void Take(ref ReadOnlySpan<byte> field, ref long value)
	{
		if (value != uint.MaxValue || field.Length < 8) return;
		value = BinaryPrimitives.ReadInt64LittleEndian(field);
		field = field[8..];
	}

	private static long FindContent(Stream zip, ZipItem item)
	{
		var local = ReadAt(zip, item.Offset, LocalSize);
		if (U32(local, 0) != LocalSignature) throw new InvalidDataException($"The entry '{item.Name}' is missing.");
		return item.Offset + LocalSize + U16(local, 26) + U16(local, 28);
	}

	private static byte[] ReadAt(Stream zip, long position, int count)
	{
		if (position < 0 || position + count > zip.Length) throw new InvalidDataException("The zip is cut off.");
		var bytes = new byte[count];
		zip.Position = position;
		zip.ReadExactly(bytes);
		return bytes;
	}

	// Of the form both headers share from "version needed" to the length of the name.
	private static void Fill(byte[] header, int at, int version, ushort method, uint crc, long packed, long length, int name)
	{
		Put16(header, at, version);
		Put16(header, at + 2, 0x800); // Names are UTF-8.
		Put16(header, at + 4, method);
		Put16(header, at + 8, 0x21); // 1980-01-01, the first day a zip knows.
		Put32(header, at + 10, crc);
		Put32(header, at + 14, checked((uint)packed));
		Put32(header, at + 18, checked((uint)length));
		Put16(header, at + 22, name);
	}

	private static void WriteLocal(Stream zip, string name, ushort method, uint crc, long packed, long length)
	{
		var bytes = Encoding.UTF8.GetBytes(name);
		var header = new byte[LocalSize];
		Put32(header, 0, LocalSignature);
		Fill(header, 4, 20, method, crc, packed, length, bytes.Length);
		zip.Write(header);
		zip.Write(bytes);
	}

	private static ZipItem Describe(string name, ushort method, uint crc, long packed, long length, long offset)
	{
		var isLong = offset >= uint.MaxValue;
		var bytes = Encoding.UTF8.GetBytes(name);
		var header = new byte[CentralSize + bytes.Length + (isLong ? 12 : 0)];
		Put32(header, 0, CentralSignature);
		Put16(header, 4, 45);
		Fill(header, 6, isLong ? 45 : 20, method, crc, packed, length, bytes.Length);
		Put32(header, 42, (uint)Math.Min(offset, uint.MaxValue));
		bytes.CopyTo(header, CentralSize);
		if (isLong)
		{
			Put16(header, 30, 12);
			Put16(header, CentralSize + bytes.Length, 1);
			Put16(header, CentralSize + bytes.Length + 2, 8);
			Put64(header, CentralSize + bytes.Length + 4, offset);
		}

		return new ZipItem(name, method, crc, packed, length, offset, header);
	}

	private static uint CrcOf(int index)
	{
		var value = (uint)index;
		for (var bit = 0; bit < 8; bit++) value = (value & 1) == 0 ? value >> 1 : (value >> 1) ^ 0xEDB88320;
		return value;
	}

	private static ushort U16(byte[] bytes, int at)
	{
		return BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(at));
	}

	private static uint U32(byte[] bytes, int at)
	{
		return BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at));
	}

	private static long I64(byte[] bytes, int at)
	{
		return BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(at));
	}

	private static void Put16(byte[] bytes, int at, int value)
	{
		BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(at), (ushort)value);
	}

	private static void Put32(byte[] bytes, int at, uint value)
	{
		BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(at), value);
	}

	private static void Put64(byte[] bytes, int at, long value)
	{
		BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(at), value);
	}
}
