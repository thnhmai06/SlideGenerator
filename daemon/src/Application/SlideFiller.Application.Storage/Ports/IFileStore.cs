/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Storage
 * File: IFileStore.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Application.Storage.Ports;

/// <summary>
///     The local file system as the application needs it. Calls pass straight through: an I/O failure surfaces as
///     the same <see cref="IOException" /> or <see cref="UnauthorizedAccessException" /> the framework throws, and
///     the caller decides what is fatal.
/// </summary>
public interface IFileStore
{
	/// <summary>Returns whether a file exists at <paramref name="path" />.</summary>
	bool FileExists(string path);

	/// <summary>Returns whether a directory exists at <paramref name="path" />.</summary>
	bool DirectoryExists(string path);

	/// <summary>Creates <paramref name="path" /> and any missing parents; does nothing when it exists.</summary>
	void CreateDirectory(string path);

	/// <summary>
	///     Returns whether files can be written to <paramref name="folder" />, or it can be created. Leaves nothing
	///     behind; a relative or invalid path gives <see langword="false" />.
	/// </summary>
	bool CanWriteTo(string folder);

	/// <summary>Returns the full paths of the immediate sub-directories of <paramref name="path" />.</summary>
	string[] GetDirectories(string path);

	/// <summary>Returns the full paths of the files directly in <paramref name="path" />.</summary>
	string[] GetFiles(string path);

	/// <summary>
	///     Copies a file, replacing the destination only when <paramref name="overwrite" /> is set. The copy can be
	///     written to, also when the source is read-only.
	/// </summary>
	void CopyFile(string source, string destination, bool overwrite);

	/// <summary>Moves a file, replacing the destination only when <paramref name="overwrite" /> is set.</summary>
	void MoveFile(string source, string destination, bool overwrite);

	/// <summary>Opens an existing file for reading, shared with other readers.</summary>
	Stream OpenRead(string path);

	/// <summary>Creates or truncates the file at <paramref name="path" /> and opens it for writing.</summary>
	Stream CreateFile(string path);

	/// <summary>Keeps an existing file to this process, so nobody else can open it, until the result is disposed.</summary>
	/// <exception cref="IOException">Another program has the file open.</exception>
	IDisposable LockFile(string path);

	/// <summary>Deletes a file; a missing file is not an error.</summary>
	void DeleteFile(string path);

	/// <summary>Deletes a directory, with its content when <paramref name="recursive" /> is set.</summary>
	void DeleteDirectory(string path, bool recursive);
}