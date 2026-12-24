/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: WorksheetOutput.cs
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
using SlideFiller.Domain.Documents.Presentations;

namespace SlideFiller.Application.Generation.Logic;

/// <summary>
///     The files of one worksheet. Its slides are made in a light presentation in the working folder, which names its
///     pictures; the whole presentation is joined into a <c>.partial</c> file beside the result and moved onto it at the
///     end, so an existing result survives a failed or cancelled run and a half-written file is never mistaken for one.
/// </summary>
/// <param name="Result">The path of the finished presentation.</param>
/// <param name="Folder">The working folder of the worksheet, which nothing else uses.</param>
internal sealed record WorksheetOutput(string Result, string Folder)
{
	/// <summary>The presentation the slides are made in.</summary>
	public string Light => Path.Combine(Folder, Path.GetFileName(Folder) + Path.GetExtension(Result));

	/// <summary>The file the pictures are joined into, beside the result.</summary>
	public string Partial => GetPartialPath(Result);

	/// <summary>The files of the join; its zip directory is saved once joining has begun.</summary>
	public PictureJoinPaths Join => new(Light, Folder, Partial, Path.Combine(Folder, "join.directory"));

	/// <summary>
	///     Returns the working file for <paramref name="outputPath" />: the same file name with
	///     <c>.partial</c> appended to the stem, in the same directory (e.g. <c>C:\o\a.pptx</c> becomes
	///     <c>C:\o\a.partial.pptx</c>). The presentation extension is kept because the presentation opener
	///     derives the file type from it.
	/// </summary>
	/// <param name="outputPath">The worksheet's final presentation path (absolute or relative).</param>
	/// <returns>The absolute working path next to the final output.</returns>
	public static string GetPartialPath(string outputPath)
	{
		outputPath = Path.GetFullPath(outputPath);
		var dir = Path.GetDirectoryName(outputPath);
		var name = Path.GetFileNameWithoutExtension(outputPath);
		var extension = Path.GetExtension(outputPath);
		var partialName = $"{name}.partial{extension}";
		return string.IsNullOrEmpty(dir) ? partialName : Path.Combine(dir, partialName);
	}

	/// <summary>
	///     Saves <paramref name="presentation" /> as the light presentation. It is written beside that file and then
	///     replaces it, so a crash while saving never damages the slides saved before.
	/// </summary>
	public void Save(IFileStore files, Presentation presentation)
	{
		var saving = Path.ChangeExtension(Light, ".saving" + Path.GetExtension(Light));
		presentation.Save(saving);
		files.MoveFile(saving, Light, true);
	}

	/// <summary>
	///     Writes a picture into the working folder under the hash of its bytes, so equal pictures are stored once.
	/// </summary>
	/// <param name="files">The file system.</param>
	/// <param name="picture">A JPEG or PNG.</param>
	/// <returns>The file name of the picture.</returns>
	public string Store(IFileStore files, MemoryStream picture)
	{
		ReadOnlySpan<byte> content = picture.TryGetBuffer(out var buffer) ? buffer : picture.ToArray();
		var name = Convert.ToHexStringLower(SHA256.HashData(content)) + (content[0] == 0xFF ? ".jpg" : ".png");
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
	///     Deletes the partial file and the working folder, leaving the result itself untouched. An I/O failure is
	///     logged, never thrown.
	/// </summary>
	/// <param name="files">The file system.</param>
	/// <param name="log">Told about the outcome.</param>
	public void Discard(IFileStore files, ILog log)
	{
		// The partial file goes first: the join takes a folder without it for one to start from, never the reverse.
		Delete(Partial, files.FileExists, files.DeleteFile, log);
		Delete(Folder, files.DirectoryExists, path => files.DeleteDirectory(path, true), log);
	}

	private static void Delete(string path, Func<string, bool> exists, Action<string> delete, ILog log)
	{
		try
		{
			if (!exists(path)) return;

			delete(path);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			log.Write(LogLevel.Warning, $"'{path}' could not be removed.", ex);
		}
	}
}