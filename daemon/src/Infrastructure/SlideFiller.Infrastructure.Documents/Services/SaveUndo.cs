/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents
 * File: SaveUndo.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.IO.Compression;
using System.Security.Cryptography;

namespace SlideFiller.Infrastructure.Documents.Services;

/// <summary>
///     The end of a presentation as it was before a save, in a file of its own. While that file is there and whole, the
///     save is not done, and putting the end back undoes it.
/// </summary>
/// <param name="path">Where the end is kept.</param>
internal sealed class SaveUndo(string path)
{
	private const int HeaderSize = sizeof(long) * 2;

	/// <summary>Keeps the file from <paramref name="offset" /> on; an empty file means there was none.</summary>
	public void Write(Stream file, long offset)
	{
		file.Position = offset;
		using var record = new FileStream(path, FileMode.Create, FileAccess.ReadWrite);
		record.Write(BitConverter.GetBytes(offset));
		record.Write(BitConverter.GetBytes(file.Length - offset));
		file.CopyTo(record);
		// Its own hash at the end: a record that a crash cut off was written before the presentation was touched.
		record.Position = 0;
		var hash = SHA256.HashData(record);
		record.Write(hash);
		record.Flush(true);
	}

	/// <summary>Says that the save is done.</summary>
	public void Discard()
	{
		if (!File.Exists(path)) return;

		// Made worthless first, and durable: a deletion that a power cut takes back would undo a good save.
		using (var record = new FileStream(path, FileMode.Truncate))
		{
			record.Flush(true);
		}

		File.Delete(path);
	}

	/// <summary>Undoes a save that is not done.</summary>
	/// <returns>Whether nothing is left to undo.</returns>
	public bool Apply(string presentation)
	{
		if (!File.Exists(path)) return true;
		// A drive that is not there now can come back with the file on it.
		if (!Directory.Exists(Path.GetDirectoryName(presentation))) return false;

		using (var record = File.OpenRead(path))
		{
			if (File.Exists(presentation) && IsWhole(record) && !IsWholeZip(presentation)) Restore(record, presentation);
		}

		Discard();
		return true;
	}

	// The save got as far as its last byte, or another file has taken the place: neither may be cut.
	private static bool IsWholeZip(string presentation)
	{
		try
		{
			using var zip = ZipFile.OpenRead(presentation);
			foreach (var entry in zip.Entries)
			{
				using var content = entry.Open();
				content.CopyTo(Stream.Null);
			}

			return true;
		}
		catch (Exception ex) when (ex is InvalidDataException or EndOfStreamException)
		{
			return false;
		}
	}

	private static bool IsWhole(FileStream record)
	{
		var content = record.Length - SHA256.HashSizeInBytes;
		if (content < HeaderSize) return false;

		using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
		var buffer = new byte[81920];
		for (var left = content; left > 0;)
		{
			var read = (int)Math.Min(left, buffer.Length);
			record.ReadExactly(buffer, 0, read);
			hash.AppendData(buffer, 0, read);
			left -= read;
		}

		var saved = new byte[SHA256.HashSizeInBytes];
		record.ReadExactly(saved);
		return hash.GetHashAndReset().AsSpan().SequenceEqual(saved);
	}

	private static void Restore(FileStream record, string presentation)
	{
		record.Position = 0;
		var header = new byte[HeaderSize];
		record.ReadExactly(header);
		var offset = BitConverter.ToInt64(header);
		var length = BitConverter.ToInt64(header, sizeof(long));
		using (var file = new FileStream(presentation, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
		{
			// Shorter than what was never touched: not the file that was being saved.
			if (file.Length < offset) return;

			file.SetLength(offset);
			if (length > 0)
			{
				file.Position = offset;
				record.CopyTo(file);
				file.SetLength(offset + length);
			}

			file.Flush(true);
		}

		if (length == 0) File.Delete(presentation);
	}
}
