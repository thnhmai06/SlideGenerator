/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents
 * File: ZipPictureJoiner.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.IO.Compression;
using System.Security.Cryptography;
using SlideFiller.Application.Documents.Ports;
using SlideFiller.Infrastructure.Documents.Adapters.Presentations;

namespace SlideFiller.Infrastructure.Documents.Services;

/// <summary>
///     Joins pictures into the zip of a presentation by appending entries, which leaves the earlier bytes alone. Only the
///     zip directory at the end is written over, so it is saved beside the pictures before each batch: after a crash the
///     file is cut back to the last durable entry and the directory is put back.
/// </summary>
/// <param name="chunkBytes">How many bytes of pictures one chunk holds; the archive keeps them in memory.</param>
internal sealed class ZipPictureJoiner(long chunkBytes = 8 * 1024 * 1024) : IPictureJoiner
{
	/// <inheritdoc />
	public IPictureJoin? Open(PictureJoinPaths paths)
	{
		paths = Full(paths);
		var presentation = Hash(paths.Presentation);
		var markers = ReadMarkers(paths.Presentation);

		var saved = SavedDirectory.Read(paths.ZipDirectory);
		if (saved is null || !saved.Presentation.AsSpan().SequenceEqual(presentation) || !Restore(paths.Target, saved))
		{
			// Nothing of value is in the target as long as every picture is still a file.
			if (!markers.Values.All(picture => File.Exists(Path.Combine(paths.Pictures, picture)))) return null;

			File.Delete(paths.ZipDirectory);
			WriteWithoutPictures(paths, markers);
			saved = SavedDirectory.Of(paths.Target, presentation, false);
			saved.Write(paths.ZipDirectory);
		}

		var pending = new Queue<KeyValuePair<string, string>>();
		using (var target = ZipFile.OpenRead(paths.Target))
		{
			var joined = target.Entries.Select(entry => entry.FullName).ToHashSet(StringComparer.Ordinal);
			foreach (var marker in markers.Where(marker => !joined.Contains(marker.Key))) pending.Enqueue(marker);
		}

		if (!pending.All(marker => File.Exists(Path.Combine(paths.Pictures, marker.Value)))) return null;

		// A crash can come between a batch becoming durable and its pictures being deleted.
		Delete(paths.Pictures, markers.Values, pending);
		return new Join(paths, saved, pending, chunkBytes);
	}

	/// <inheritdoc />
	public bool TakeBack(PictureJoinPaths paths)
	{
		paths = Full(paths);
		var markers = ReadMarkers(paths.Presentation);
		var saved = SavedDirectory.Read(paths.ZipDirectory);
		if (saved is not null && saved.Presentation.AsSpan().SequenceEqual(Hash(paths.Presentation)) &&
		    Restore(paths.Target, saved))
		{
			using var target = ZipFile.OpenRead(paths.Target);
			foreach (var (name, picture) in markers)
			{
				var path = Path.Combine(paths.Pictures, picture);
				if (File.Exists(path) || target.GetEntry(name) is not { } entry) continue;

				using (var from = entry.Open())
				using (var to = new FileStream(path + ".tmp", FileMode.Create))
				{
					from.CopyTo(to);
					to.Flush(true);
				}

				File.Move(path + ".tmp", path, true);
			}
		}

		if (!markers.Values.All(picture => File.Exists(Path.Combine(paths.Pictures, picture)))) return false;

		// The directory goes last: it tells that a join was begun.
		File.Delete(paths.Target);
		File.Delete(paths.ZipDirectory);
		return true;
	}

	private static PictureJoinPaths Full(PictureJoinPaths paths)
	{
		return new PictureJoinPaths(Path.GetFullPath(paths.Presentation), Path.GetFullPath(paths.Pictures),
			Path.GetFullPath(paths.Target), Path.GetFullPath(paths.ZipDirectory));
	}

	private static byte[] Hash(string path)
	{
		using var stream = File.OpenRead(path);
		return SHA256.HashData(stream);
	}

	// The entries that only name a picture, and the picture each names.
	private static Dictionary<string, string> ReadMarkers(string presentation)
	{
		var markers = new Dictionary<string, string>(StringComparer.Ordinal);
		using var zip = ZipFile.OpenRead(presentation);
		// By size and content: the name of a media entry says nothing, and a marker is tiny.
		foreach (var entry in zip.Entries.Where(entry => entry.Length <= LinkedPictures.Longest))
		{
			using var content = entry.Open();
			if (LinkedPictures.Read(content) is { } picture) markers.Add(entry.FullName, picture);
		}

		return markers;
	}

	private static void WriteWithoutPictures(PictureJoinPaths paths, Dictionary<string, string> markers)
	{
		using var file = new FileStream(paths.Target, FileMode.Create, FileAccess.ReadWrite);
		using (var source = ZipFile.OpenRead(paths.Presentation))
		using (var target = new ZipArchive(file, ZipArchiveMode.Create, true))
		{
			foreach (var entry in source.Entries.Where(entry => !markers.ContainsKey(entry.FullName)))
			{
				using var from = entry.Open();
				using var to = target.CreateEntry(entry.FullName).Open();
				from.CopyTo(to);
			}
		}

		file.Flush(true);
	}

	// Brings the target back to its durable state, or says that it is not the file that was left.
	private static bool Restore(string target, SavedDirectory saved)
	{
		if (!File.Exists(target)) return false;

		using (var file = new FileStream(target, FileMode.Open, FileAccess.ReadWrite))
		{
			if (!saved.IsBatchOpen)
			{
				// Catches a file that was saved again or cut; not bytes changed in place inside an entry.
				if (file.Length != saved.Offset + saved.Bytes.Length) return false;

				var tail = new byte[saved.Bytes.Length];
				file.Position = saved.Offset;
				file.ReadExactly(tail);
				return tail.AsSpan().SequenceEqual(saved.Bytes);
			}

			if (file.Length < saved.Offset) return false;

			file.SetLength(saved.Offset);
			file.Position = saved.Offset;
			file.Write(saved.Bytes);
			file.Flush(true);
		}

		// The length says nothing after a torn batch, so every entry is read: the archive checks its CRC.
		try
		{
			using var zip = ZipFile.OpenRead(target);
			foreach (var entry in zip.Entries) Drain(entry);
			return true;
		}
		catch (InvalidDataException)
		{
			return false;
		}
	}

	private static void Drain(ZipArchiveEntry entry)
	{
		using var content = entry.Open();
		content.CopyTo(Stream.Null);
	}

	private static void Delete(string folder, IEnumerable<string> pictures,
		IEnumerable<KeyValuePair<string, string>> pending)
	{
		var needed = pending.Select(marker => marker.Value).ToHashSet(StringComparer.Ordinal);
		foreach (var picture in pictures.Where(picture => !needed.Contains(picture)))
			File.Delete(Path.Combine(folder, picture));
	}

	private sealed class Join(
		PictureJoinPaths paths,
		SavedDirectory saved,
		Queue<KeyValuePair<string, string>> pending,
		long chunkBytes) : IPictureJoin
	{
		private readonly List<KeyValuePair<string, string>> _appended = [];
		private SavedDirectory _saved = saved;
		private bool _isBroken;

		// The name is the hash of the bytes, checked as they are copied: a power cut can leave a file empty or wrong.
		private static void Append(Stream entry, FileStream picture, string path)
		{
			using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
			var buffer = new byte[81920];
			int read;
			while ((read = picture.Read(buffer)) > 0)
			{
				hash.AppendData(buffer, 0, read);
				entry.Write(buffer, 0, read);
			}

			if (Convert.ToHexString(hash.GetHashAndReset())
			    .Equals(Path.GetFileNameWithoutExtension(path), StringComparison.OrdinalIgnoreCase))
				return;

			// Deleted, so that opening again says the slides have to be made again.
			picture.Dispose();
			File.Delete(path);
			throw new InvalidDataException($"The picture '{Path.GetFileName(path)}' is not what was written.");
		}

		/// <inheritdoc />
		public bool AddChunk()
		{
			ThrowIfBroken();
			if (pending.Count == 0) return false;

			_isBroken = true;
			if (_appended.Count == 0)
			{
				_saved = _saved with { IsBatchOpen = true };
				_saved.Write(paths.ZipDirectory);
			}

			using (var zip = ZipFile.Open(paths.Target, ZipArchiveMode.Update))
			{
				long added = 0;
				while (pending.TryPeek(out var next))
				{
					var path = Path.Combine(paths.Pictures, next.Value);
					using var picture = File.OpenRead(path);
					if (added > 0 && added + picture.Length > chunkBytes) break;

					// JPEG and PNG do not get smaller.
					using var entry = zip.CreateEntry(next.Key, CompressionLevel.NoCompression).Open();
					added += picture.Length;
					Append(entry, picture, path);
					_appended.Add(pending.Dequeue());
				}
			}

			_isBroken = false;
			return true;
		}

		/// <inheritdoc />
		public void MakeDurable()
		{
			ThrowIfBroken();
			if (_appended.Count == 0) return;

			_isBroken = true;
			using (var file = new FileStream(paths.Target, FileMode.Open, FileAccess.ReadWrite))
			{
				file.Flush(true);
			}

			using (var zip = ZipFile.OpenRead(paths.Target))
			{
				foreach (var (name, _) in _appended)
					Drain(zip.GetEntry(name) ?? throw new InvalidDataException($"The entry '{name}' is missing."));
			}

			// Recorded before any picture goes: from here on the target is the only place they are.
			_saved = SavedDirectory.Of(paths.Target, _saved.Presentation, false);
			_saved.Write(paths.ZipDirectory);
			Delete(paths.Pictures, _appended.Select(marker => marker.Value), pending);
			_appended.Clear();
			_isBroken = false;
		}

		private void ThrowIfBroken()
		{
			if (_isBroken) throw new InvalidOperationException("The join failed; open it again.");
		}
	}

	/// <summary>The end of the target as it was last durable, and whether a batch was being appended since.</summary>
	private sealed record SavedDirectory(byte[] Presentation, bool IsBatchOpen, long Offset, byte[] Bytes)
	{
		public static SavedDirectory Of(string target, byte[] presentation, bool isBatchOpen)
		{
			using var file = File.OpenRead(target);
			var offset = FindDirectory(file);
			var bytes = new byte[file.Length - offset];
			file.Position = offset;
			file.ReadExactly(bytes);
			return new SavedDirectory(presentation, isBatchOpen, offset, bytes);
		}

		public static SavedDirectory? Read(string path)
		{
			if (!File.Exists(path)) return null;

			using var reader = new BinaryReader(File.OpenRead(path));
			return new SavedDirectory(reader.ReadBytes(SHA256.HashSizeInBytes), reader.ReadBoolean(),
				reader.ReadInt64(), reader.ReadBytes(reader.ReadInt32()));
		}

		// shortcut: the folder itself is not flushed; a power cut can bring back the older file, which costs a redo.
		public void Write(string path)
		{
			using (var writer = new BinaryWriter(new FileStream(path + ".tmp", FileMode.Create)))
			{
				writer.Write(Presentation);
				writer.Write(IsBatchOpen);
				writer.Write(Offset);
				writer.Write(Bytes.Length);
				writer.Write(Bytes);
				writer.Flush();
				((FileStream)writer.BaseStream).Flush(true);
			}

			File.Move(path + ".tmp", path, true);
		}

		// Reads the end record of a zip without a comment, which is how .NET writes it, and its Zip64 form.
		private static long FindDirectory(FileStream file)
		{
			using var reader = new BinaryReader(file, System.Text.Encoding.UTF8, true);
			file.Position = file.Length - 22;
			if (reader.ReadUInt32() != 0x06054b50) throw new InvalidDataException("The zip has no end record.");

			file.Position = file.Length - 12;
			var count = reader.ReadUInt16();
			var size = reader.ReadUInt32();
			var offset = reader.ReadUInt32();
			if (count != ushort.MaxValue && size != uint.MaxValue && offset != uint.MaxValue) return offset;

			// The locator before the end record says where the Zip64 end record is.
			file.Position = file.Length - 22 - 20 + 8;
			file.Position = reader.ReadInt64() + 48;
			return reader.ReadInt64();
		}
	}
}
