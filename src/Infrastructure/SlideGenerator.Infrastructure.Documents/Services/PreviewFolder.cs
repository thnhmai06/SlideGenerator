/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents
 * File: PreviewFolder.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Globalization;
using SlideGenerator.Infrastructure.Storage.Services;
using SlideGenerator.Shared;

namespace SlideGenerator.Infrastructure.Documents.Services;

/// <summary>
///     Locates where the rendered slide previews of one version of a presentation file are kept:
///     <c>{previews}/{hash of the path}/{last write time}-{hash of the fallback font}</c>. A save or another font gives a
///     new folder, so outdated previews are never reused; they are deleted when the file is next rendered.
/// </summary>
internal static class PreviewFolder
{
	/// <summary>Returns the folder of the current version of <paramref name="path" />, dropping older versions.</summary>
	/// <param name="path">The path of the presentation file.</param>
	/// <param name="font">The font the previews fall back to.</param>
	public static string For(string path, string font)
	{
		path = Path.GetFullPath(path);
		var root = Path.Combine(NameAndPaths.TempFolder.PreviewsPath, path.HashText());
		var current = Path.Combine(root,
			string.Create(CultureInfo.InvariantCulture, $"{File.GetLastWriteTimeUtc(path).Ticks}-{font.HashText()}"));
		DeleteOtherVersions(root, current);
		return current;
	}

	private static void DeleteOtherVersions(string root, string current)
	{
		try
		{
			if (!Directory.Exists(root)) return;
			foreach (var version in Directory.EnumerateDirectories(root))
				if (!string.Equals(version, current, StringComparison.Ordinal))
					Directory.Delete(version, true);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			// A version that cannot be removed now is cleared with the previews at the next start.
			_ = ex;
		}
	}
}