/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Storage
 * File: LocalFileStore.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Application.Storage.Ports;

namespace SlideFiller.Infrastructure.Storage.Services;

/// <summary>The <see cref="IFileStore" /> over the machine's local file system.</summary>
internal sealed class LocalFileStore : IFileStore
{
	/// <inheritdoc />
	public bool FileExists(string path)
	{
		return File.Exists(path);
	}

	/// <inheritdoc />
	public bool DirectoryExists(string path)
	{
		return Directory.Exists(path);
	}

	/// <inheritdoc />
	public void CreateDirectory(string path)
	{
		Directory.CreateDirectory(path);
	}

	/// <inheritdoc />
	public bool CanWriteTo(string folder)
	{
		if (!Path.IsPathFullyQualified(folder) || folder.Contains('\0')) return false;

		var existing = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
		var isMissing = false;
		while (!Directory.Exists(existing))
		{
			if (File.Exists(existing) || Path.GetFileName(existing).IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
			    Path.GetDirectoryName(existing) is not { } parent)
				return false;
			existing = parent;
			isMissing = true;
		}

		// A missing folder has to be created, which can be allowed where creating a file is not, and the reverse.
		var probe = Path.Combine(existing, $".{Guid.NewGuid():N}.tmp");
		try
		{
			if (isMissing)
			{
				Directory.CreateDirectory(probe);
				Directory.Delete(probe);
			}
			else
			{
				new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1,
					FileOptions.DeleteOnClose).Dispose();
			}

			return true;
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			return false;
		}
	}

	public string[] GetDirectories(string path)
	{
		return Directory.GetDirectories(path);
	}

	/// <inheritdoc />
	public string[] GetFiles(string path)
	{
		return Directory.GetFiles(path);
	}

	/// <inheritdoc />
	public void CopyFile(string source, string destination, bool overwrite)
	{
		File.Copy(source, destination, overwrite);
		// The copy inherits the read-only flag, and Windows does not replace such a file.
		File.SetAttributes(destination, File.GetAttributes(destination) & ~FileAttributes.ReadOnly);
	}

	/// <inheritdoc />
	public void MoveFile(string source, string destination, bool overwrite)
	{
		File.Move(source, destination, overwrite);
	}

	/// <inheritdoc />
	public Stream OpenRead(string path)
	{
		return File.OpenRead(path);
	}

	/// <inheritdoc />
	public Stream CreateFile(string path)
	{
		return new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
	}

	/// <inheritdoc />
	public IDisposable LockFile(string path)
	{
		return new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
	}

	/// <inheritdoc />
	public void DeleteFile(string path)
	{
		File.Delete(path);
	}

	/// <inheritdoc />
	public void DeleteDirectory(string path, bool recursive)
	{
		Directory.Delete(path, recursive);
	}
}