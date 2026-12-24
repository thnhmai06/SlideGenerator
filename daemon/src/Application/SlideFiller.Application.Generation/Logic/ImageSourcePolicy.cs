/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: ImageSourcePolicy.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Application.Generation.Logic;

/// <summary>
///     What a worksheet cell value is allowed to mean as an image source (see <see cref="ImageSourcePolicy" />).
/// </summary>
internal enum ImageSourceKind
{
	/// <summary>The cell names no source.</summary>
	Blank,

	/// <summary>A full local path, accepted only because the request allows local paths.</summary>
	LocalFile,

	/// <summary>An absolute <c>http</c>/<c>https</c> URL that may be inspected and downloaded.</summary>
	Url,

	/// <summary>Not a usable source; it must never reach the network or the file system.</summary>
	NotAPicture,

	/// <summary>A local path that is not absolute.</summary>
	PathNotFull
}

/// <summary>
///     Decides what an image-source cell value may mean, so a data file cannot make the application read local files
///     when the request forbids it, and free text such as <c>John Smith</c> is never turned into a network request.
///     A value is accepted as a URL only when, after prepending <c>https://</c> to a scheme-less value, it parses as
///     an absolute <c>http</c>/<c>https</c> URI whose host is a dotted DNS name or an IP address. Paths are judged
///     the same on every operating system.
/// </summary>
/// <remarks>
///     A recipe's own <c>FallbackImagePath</c> is <em>not</em> subject to this policy: it belongs to the recipe
///     author and is always allowed.
/// </remarks>
internal static class ImageSourcePolicy
{
	private static readonly string[] ImageExtensions =
		[".jpg", ".jpeg", ".jfif", ".png", ".gif", ".bmp", ".tif", ".tiff", ".webp", ".heic", ".heif", ".avif", ".svg"];

	/// <summary>Classifies a cell value.</summary>
	/// <param name="source">The raw cell value.</param>
	/// <param name="allowLocalPaths">Whether the request permits cell values that name local files.</param>
	/// <param name="url">
	///     The parsed URL when the result is <see cref="ImageSourceKind.Url" />; otherwise
	///     <see langword="null" />.
	/// </param>
	/// <returns>What the value is allowed to mean.</returns>
	public static ImageSourceKind Classify(string? source, bool allowLocalPaths, out Uri? url)
	{
		url = null;
		if (string.IsNullOrWhiteSpace(source)) return ImageSourceKind.Blank;

		var value = source.Trim();
		if (IsFullPath(value)) return allowLocalPaths ? ImageSourceKind.LocalFile : ImageSourceKind.NotAPicture;

		if (!value.Contains("://", StringComparison.Ordinal))
		{
			if (IsRelativePath(value)) return ImageSourceKind.PathNotFull;
			value = "https://" + value;
		}

		if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)) return ImageSourceKind.NotAPicture;
		if (uri.Scheme is not ("http" or "https")) return ImageSourceKind.NotAPicture;

		var hostType = Uri.CheckHostName(uri.Host);
		if (hostType is not (UriHostNameType.Dns or UriHostNameType.IPv4 or UriHostNameType.IPv6))
			return ImageSourceKind.NotAPicture;
		if (hostType == UriHostNameType.Dns && !uri.Host.Contains('.', StringComparison.Ordinal))
			return ImageSourceKind.NotAPicture;

		url = uri;
		return ImageSourceKind.Url;
	}

	// "/x", "//server/x", "\\server\x" and "X:\x" or "X:/x".
	private static bool IsFullPath(string value)
	{
		return value.StartsWith('/') || value.StartsWith(@"\\", StringComparison.Ordinal) ||
		       (value.Length > 2 && char.IsAsciiLetter(value[0]) && value[1] == ':' && value[2] is '\\' or '/');
	}

	private static bool IsRelativePath(string value)
	{
		if (value.Contains('\\') || value.StartsWith("./") || value.StartsWith("../")) return true;

		// Plain text such as "N/A" is no path, so a picture has to be named.
		if (value.Contains('?') || !ImageExtensions.Any(e => value.EndsWith(e, StringComparison.OrdinalIgnoreCase)))
			return false;

		// A first segment without a dot is a folder, not a host; "[" opens an IPv6 host.
		var slash = value.IndexOf('/');
		return slash < 0 || (!value.StartsWith('[') && !value.AsSpan(0, slash).Contains('.'));
	}
}
