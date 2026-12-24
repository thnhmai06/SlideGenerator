/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Cloud.Tests
 * File: DiskFileStore.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Application.Storage.Ports;

namespace SlideFiller.Infrastructure.Cloud.Tests.Helpers;

/// <summary>An <see cref="IFileStore" /> over the real disk, limited to what the cloud client uses.</summary>
internal sealed class DiskFileStore : IFileStore
{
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
	public bool CanWriteTo(string folder)
	{
		throw new NotSupportedException();
	}

	/// <inheritdoc />
	public IDisposable LockFile(string path)
	{
		throw new NotSupportedException();
	}

	/// <inheritdoc />
	public void DeleteFile(string path)
	{
		File.Delete(path);
	}

	/// <inheritdoc />
	public bool FileExists(string path)
	{
		throw new NotSupportedException();
	}

	/// <inheritdoc />
	public bool DirectoryExists(string path)
	{
		throw new NotSupportedException();
	}

	/// <inheritdoc />
	public void CreateDirectory(string path)
	{
		throw new NotSupportedException();
	}

	/// <inheritdoc />
	public string[] GetFiles(string path)
	{
		return Directory.GetFiles(path);
	}

	public string[] GetDirectories(string path)
	{
		throw new NotSupportedException();
	}

	/// <inheritdoc />
	public void CopyFile(string source, string destination, bool overwrite)
	{
		throw new NotSupportedException();
	}

	/// <inheritdoc />
	public void MoveFile(string source, string destination, bool overwrite)
	{
		throw new NotSupportedException();
	}

	/// <inheritdoc />
	public void DeleteDirectory(string path, bool recursive)
	{
		throw new NotSupportedException();
	}
}