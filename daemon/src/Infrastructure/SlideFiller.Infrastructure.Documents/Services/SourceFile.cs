/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents
 * File: SourceFile.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Shared;

namespace SlideFiller.Infrastructure.Documents.Services;

/// <summary>Reads a document whole, so that it is not held while it is worked on.</summary>
internal static class SourceFile
{
	/// <summary>Reads the file at <paramref name="path" />, or says why it cannot be had.</summary>
	/// <param name="path">The file to read.</param>
	/// <param name="notFound">The problem of a file that is not there or cannot be reached.</param>
	/// <param name="locked">The problem of a file that another program holds.</param>
	public static Result<MemoryStream> Read(string path, Func<Problem> notFound, Func<Problem> locked)
	{
		try
		{
			using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
			var content = new MemoryStream();
			file.CopyTo(content);
			content.Position = 0;
			return content;
		}
		catch (IOException ex) when (IsHeld(ex))
		{
			return locked();
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			return notFound();
		}
	}

	// Windows reports a sharing or a lock violation; elsewhere the result is the errno of the refused advisory lock
	// (EWOULDBLOCK), which only sees a program that takes such a lock.
	private static bool IsHeld(IOException exception)
	{
		if (OperatingSystem.IsWindows()) return (exception.HResult & 0xFFFF) is 32 or 33;
		return exception.HResult == (OperatingSystem.IsLinux() ? 11 : 35);
	}
}
