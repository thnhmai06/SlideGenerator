/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: WorksheetFiles.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using SlideFiller.Application.Documents.Ports;
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Application.Storage.Ports;

namespace SlideFiller.Application.Generation.Logic;

/// <summary>The files of one worksheet: the presentation, and the folder where its pictures wait for the next save.</summary>
/// <param name="Result">The path of the presentation.</param>
/// <param name="Folder">The working folder of the worksheet, which nothing else uses.</param>
internal sealed record WorksheetFiles(string Result, string Folder)
{
	/// <summary>The files a save works on.</summary>
	public PresentationPaths Paths => new(Result, Folder);

	/// <summary>
	///     Writes a picture into the working folder under the hash of its bytes, so equal pictures are stored once.
	/// </summary>
	/// <param name="files">The file system.</param>
	/// <param name="picture">A PNG.</param>
	/// <returns>The file name of the picture.</returns>
	public string Store(IFileStore files, MemoryStream picture)
	{
		ReadOnlySpan<byte> content = picture.TryGetBuffer(out var buffer) ? buffer : picture.ToArray();
		var name = Convert.ToHexStringLower(SHA256.HashData(content)) + ".png";
		var path = Path.Combine(Folder, name);
		if (files.FileExists(path)) return name;

		using (var file = files.CreateFile(path + ".tmp"))
		{
			file.Write(content);
		}

		files.MoveFile(path + ".tmp", path, true);
		return name;
	}

	/// <summary>
	///     Deletes the working folder, leaving the presentation itself untouched. An I/O failure is logged, never thrown.
	/// </summary>
	/// <param name="files">The file system.</param>
	/// <param name="log">Told about the outcome.</param>
	public void Discard(IFileStore files, ILog log)
	{
		try
		{
			if (files.DirectoryExists(Folder)) files.DeleteDirectory(Folder, true);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			log.Write(LogLevel.Warning, $"'{Folder}' could not be removed.", ex);
		}
	}
}
