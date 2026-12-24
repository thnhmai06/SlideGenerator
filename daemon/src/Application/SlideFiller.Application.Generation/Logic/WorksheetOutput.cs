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

using Microsoft.Extensions.Logging;
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Application.Storage.Ports;
using SlideFiller.Domain.Documents.Presentations;

namespace SlideFiller.Application.Generation.Logic;

/// <summary>
///     The working (<c>.partial</c>) file a worksheet writes to before committing: the presentation is only moved
///     onto the worksheet's final presentation path once every phase has succeeded, so an existing result survives a failed
///     or cancelled run and a half-written file is never mistaken for one.
/// </summary>
internal static class WorksheetOutput
{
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
	///     Saves <paramref name="presentation" /> as the working file of <paramref name="outputPath" />. It is written
	///     beside that file and then replaces it, so a crash while saving never damages the rows saved before.
	/// </summary>
	public static void SavePartial(IFileStore files, Presentation presentation, string outputPath)
	{
		var savingPath = GetSavingPath(outputPath);
		presentation.Save(savingPath);
		files.MoveFile(savingPath, GetPartialPath(outputPath), true);
	}

	/// <summary>
	///     Deletes the working files of <paramref name="outputPath" /> if they exist, leaving the final output
	///     itself untouched. Used when a worksheet ends without completing; an I/O failure is logged, never thrown.
	/// </summary>
	/// <param name="files">The file system the working file lives on.</param>
	/// <param name="outputPath">The worksheet's final presentation path.</param>
	/// <param name="log">Told about the outcome.</param>
	public static void DiscardPartial(IFileStore files, string outputPath, ILog log)
	{
		foreach (var path in (string[])[GetPartialPath(outputPath), GetSavingPath(outputPath)])
			try
			{
				if (!files.FileExists(path)) continue;

				files.DeleteFile(path);
				log.Write(LogLevel.Debug, $"Removed the working file '{path}'.");
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
				log.Write(LogLevel.Warning, $"The working file '{path}' could not be removed.", ex);
			}
	}

	/// <summary>Returns the file a save is written to before it becomes the working file.</summary>
	private static string GetSavingPath(string outputPath)
	{
		return Path.ChangeExtension(GetPartialPath(outputPath), ".saving" + Path.GetExtension(outputPath));
	}
}