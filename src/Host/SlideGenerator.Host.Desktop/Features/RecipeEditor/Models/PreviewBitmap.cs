/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Host.Desktop
 * File: PreviewBitmap.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Avalonia.Media.Imaging;

namespace SlideGenerator.Host.Desktop.Features.RecipeEditor.Models;

/// <summary>Decodes a stored slide preview into a <see cref="Bitmap" />.</summary>
public static class PreviewBitmap
{
	/// <summary>
	///     Decodes the PNG at <paramref name="path" />, reading it through a stream that is closed right after
	///     so the preview file is never left locked.
	/// </summary>
	/// <returns>The bitmap, or <see langword="null" /> when the file is missing or cannot be decoded.</returns>
	public static Bitmap? Load(string path)
	{
		try
		{
			using var file = File.OpenRead(path);
			return new Bitmap(file);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
		                               or InvalidOperationException)
		{
			return null;
		}
	}
}
