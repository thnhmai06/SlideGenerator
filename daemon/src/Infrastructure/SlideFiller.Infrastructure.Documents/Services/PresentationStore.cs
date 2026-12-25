/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents
 * File: PresentationStore.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.IO.Compression;
using System.Security.Cryptography;
using DocumentFormat.OpenXml.Packaging;
using SlideFiller.Application.Documents.Ports;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Infrastructure.Documents.Adapters.Presentations;
using SlideFiller.Shared;

namespace SlideFiller.Infrastructure.Documents.Services;

/// <summary>
///     Saves a presentation by leaving the entries of its zip that did not change where they are. What is new goes behind
///     them, then the parts every save changes, then the directory, so the next save only cuts off the end.
/// </summary>
internal sealed class PresentationStore(ITemplateEngine templateEngine) : IPresentationStore
{
	/// <inheritdoc />
	public bool Recover(PresentationPaths paths)
	{
		paths = Full(paths);
		return UndoOf(paths).Apply(paths.Presentation);
	}

	/// <inheritdoc />
	public IPresentationFile Open(PresentationPaths paths)
	{
		paths = Full(paths);
		UndoOf(paths).Apply(paths.Presentation);
		return new HeldFile(paths, templateEngine);
	}

	private static PresentationPaths Full(PresentationPaths paths)
	{
		return new PresentationPaths(Path.GetFullPath(paths.Presentation), Path.GetFullPath(paths.Folder));
	}

	private static SaveUndo UndoOf(PresentationPaths paths)
	{
		return new SaveUndo(Path.Combine(paths.Folder, "save.undo"));
	}

	private sealed class HeldFile : IPresentationFile
	{
		private readonly PresentationPaths _paths;
		private readonly ITemplateEngine _templateEngine;
		private readonly SaveUndo _undo;
		private FileStream? _file;
		private bool _isSaving;

		// What the file holds, where its directory begins, and which entry is which picture of this session.
		private List<ZipItem> _items = [];
		private long _end;
		private Dictionary<string, string> _pictures = new(StringComparer.Ordinal);

		public HeldFile(PresentationPaths paths, ITemplateEngine templateEngine)
		{
			_paths = paths;
			_templateEngine = templateEngine;
			_undo = UndoOf(paths);
			if (File.Exists(paths.Presentation)) _file = Hold(FileMode.Open);
		}

		public bool Exists => _file is { Length: > 0 };

		public Result<Presentation> Read()
		{
			var file = _file ?? throw new InvalidOperationException("There is no file to read.");
			var path = _paths.Presentation;
			var light = new MemoryStream();
			try
			{
				file.Position = 0;
				if (OpenXmlPackage.IsEncryptedOfficeFile(file)) return new TemplateProblem.PasswordProtected(path);

				(_items, _end) = ZipDirectory.Read(file);
				_pictures.Clear();
				// shortcut: pictures that another program packed again are loaded whole; when that takes too much memory,
				// take every picture that is not small for a saved one.
				ZipDirectory.Write(light, [
					.. _items.Select(item => IsStoredPicture(item)
						? ZipDirectory.Add(light, item.Name, new MemoryStream(LinkedPictures.Mark(LinkedPictures.Saved)))
						: ZipDirectory.Copy(file, item, light))
				]);
			}
			catch (Exception ex) when (ex is InvalidDataException or FileFormatException or OverflowException)
			{
				return new TemplateProblem.Corrupt(path);
			}

			light.Position = 0;
			return OpenXmlPresentationService.Load(light, new PresentationIdentifier(path), true, _templateEngine);
		}

		public void Replace()
		{
			Directory.CreateDirectory(Path.GetDirectoryName(_paths.Presentation)!);
			_undo.Write(Stream.Null, 0);
			_isSaving = true;
			_file ??= Hold(FileMode.OpenOrCreate);
			_file.SetLength(0);
			_items = [];
			_end = 0;
			_pictures.Clear();
		}

		public void Save(Presentation presentation)
		{
			var file = _file ?? throw new InvalidOperationException("There is no file to save to.");
			// Elsewhere than on Windows a file can be deleted or replaced while it is held, and what is written then is lost.
			if (new FileInfo(_paths.Presentation).Length != file.Length)
				throw new IOException($"'{_paths.Presentation}' was replaced while it was being made.");

			using var light = ((OpenXmlPresentation)presentation).Store(_paths.Presentation);
			var (kept, fresh, pictures) = Compare(light);

			var end = FindEnd(kept);
			// Until a first save is done, undoing it means that there is no file.
			if (!_isSaving) _undo.Write(file, end);
			_isSaving = true;

			file.SetLength(end);
			file.Position = end;
			var added = fresh.OrderBy(entry => IsAlwaysNew(entry.Item.Name)).Select(entry => entry.Picture is { } picture
				? AddPicture(file, entry.Item.Name, picture)
				: ZipDirectory.Copy(light, entry.Item, file)).ToList();
			_end = file.Position;
			_items = [.. kept, .. added];
			ZipDirectory.Write(file, _items);
			file.Flush(true);
			Verify(file, added);

			_undo.Discard();
			_isSaving = false;
			_pictures = pictures;
			foreach (var picture in fresh.Select(entry => entry.Picture).OfType<string>().Distinct())
				File.Delete(Path.Combine(_paths.Folder, picture));
		}

		// Tells the entries that stay where they are from those that have to be written.
		private (List<ZipItem> Kept, List<(ZipItem Item, string? Picture)> Fresh, Dictionary<string, string> Pictures)
			Compare(Stream light)
		{
			var before = new Dictionary<string, ZipItem>(StringComparer.Ordinal);
			foreach (var item in _items) before[item.Name] = item;

			var kept = new List<ZipItem>();
			var fresh = new List<(ZipItem Item, string? Picture)>();
			var pictures = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach (var item in ZipDirectory.Read(light).Items)
			{
				var picture = item.Length > LinkedPictures.Longest ? null : ReadMarker(light, item);
				var old = IsAlwaysNew(item.Name) ? null : before.GetValueOrDefault(item.Name);
				if (old is not null && IsSame(old, item, picture)) kept.Add(old);
				else if (picture == LinkedPictures.Saved)
					throw new InvalidDataException($"The saved picture '{item.Name}' is not in the file.");
				else fresh.Add((item, picture));
				if (picture is not null and not LinkedPictures.Saved) pictures[item.Name] = picture;
			}

			return (kept, fresh, pictures);
		}

		private bool IsSame(ZipItem old, ZipItem item, string? picture)
		{
			return picture switch
			{
				null => old.Crc == item.Crc && old.Length == item.Length,
				LinkedPictures.Saved => true,
				// A name is used again once its part is gone, so the name alone says nothing.
				_ => _pictures.GetValueOrDefault(item.Name) == picture
			};
		}

		public void Dispose()
		{
			try
			{
				_file?.Dispose();
			}
			catch (IOException) when (_isSaving)
			{
				// It writes what it still holds, which fails again on a full disk. The file is closed all the same.
			}

			if (!_isSaving) return;

			_isSaving = false;
			try
			{
				_undo.Apply(_paths.Presentation);
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
				// What undoes it stays for the next time.
			}
		}

		private FileStream Hold(FileMode mode)
		{
			return new FileStream(_paths.Presentation, mode, FileAccess.ReadWrite, FileShare.None);
		}

		// Only pictures are stored unpacked here, and one that the template stored so is as good where it is.
		private static bool IsStoredPicture(ZipItem item)
		{
			return item.Method == ZipDirectory.Stored && item.Length > LinkedPictures.Longest &&
			       Path.GetExtension(item.Name).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg";
		}

		// They change with every slide, so they are always at the end, where a save cuts them off.
		private static bool IsAlwaysNew(string name)
		{
			return name is "[Content_Types].xml" or "ppt/presentation.xml" or "ppt/_rels/presentation.xml.rels" ||
			       (name.StartsWith("docProps/", StringComparison.Ordinal) && name.EndsWith(".xml", StringComparison.Ordinal));
		}

		private static string? ReadMarker(Stream light, ZipItem item)
		{
			using var content = ZipDirectory.Open(light, item);
			return LinkedPictures.Read(content);
		}

		// Where the last kept entry ends: at the next one, whatever that is.
		private long FindEnd(List<ZipItem> kept)
		{
			if (kept.Count == 0) return 0;

			var last = kept.Max(item => item.Offset);
			return _items.Select(item => item.Offset).Where(offset => offset > last).Append(_end).Min();
		}

		private ZipItem AddPicture(FileStream file, string name, string picture)
		{
			using var content = File.OpenRead(Path.Combine(_paths.Folder, picture));
			using var hash = SHA256.Create();
			using var hashed = new CryptoStream(content, hash, CryptoStreamMode.Read);
			var item = ZipDirectory.Add(file, name, hashed);
			return Convert.ToHexString(hash.Hash!)
				.Equals(Path.GetFileNameWithoutExtension(picture), StringComparison.OrdinalIgnoreCase)
				? item
				: throw new InvalidDataException($"The picture '{picture}' is not what was written.");
		}

		// The archive checks the CRC of what it reads.
		private static void Verify(FileStream file, List<ZipItem> added)
		{
			using var zip = new ZipArchive(file, ZipArchiveMode.Read, true);
			foreach (var item in added)
			{
				using var content = (zip.GetEntry(item.Name)
				                     ?? throw new InvalidDataException($"The entry '{item.Name}' is missing.")).Open();
				content.CopyTo(Stream.Null);
			}
		}
	}
}
