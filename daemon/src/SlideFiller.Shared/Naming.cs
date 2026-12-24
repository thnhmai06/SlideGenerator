/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Shared
 * File: Naming.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text;

namespace SlideFiller.Shared;

public static class Naming
{
	// Union with Windows-specific chars so sanitization is consistent across platforms.
	private static readonly char[] InvalidFileNameChars =
		[.. Path.GetInvalidFileNameChars().Union(['"', '<', '>', '|', ':', '*', '?', '\\', '/'])];

	/// <summary>
	///     Normalizes a file name by replacing invalid characters with underscores.
	/// </summary>
	/// <param name="value">The original string to normalize.</param>
	/// <param name="default">The default value to return if the input is null, empty, or whitespace.</param>
	/// <returns>A safe string suitable for use as a file or directory name.</returns>
	public static string SanitizeFileName(string? value, string? @default = null)
	{
		@default ??= string.Empty;
		if (string.IsNullOrWhiteSpace(value)) return @default;

		var normalized = value.Trim();
		normalized = string.Join("_",
			normalized.Split(InvalidFileNameChars, StringSplitOptions.RemoveEmptyEntries));

		return string.IsNullOrWhiteSpace(normalized) ? @default : normalized;
	}

	private const int FolderLength = 60;

	private static readonly HashSet<string> DeviceNames = new(StringComparer.OrdinalIgnoreCase)
	{
		"CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$",
		"COM0", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "COM¹", "COM²", "COM³",
		"LPT0", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9", "LPT¹", "LPT²", "LPT³"
	};

	/// <summary>Gets how two names are told apart: composed the same way (NFC) and ignoring case.</summary>
	public static IEqualityComparer<string> Names { get; } =
		EqualityComparer<string>.Create((left, right) => Key(left) == Key(right),
			name => Key(name).GetHashCode(StringComparison.Ordinal));

	/// <summary>Returns the form under which equal names are the same string, such as a database key.</summary>
	/// <param name="name">A name; <see langword="null" /> counts as empty.</param>
	public static string Key(string? name)
	{
		return (name ?? string.Empty).Normalize(NormalizationForm.FormC).ToUpperInvariant();
	}

	/// <summary>
	///     Returns the name of the folder or file of something called <paramref name="name" />: forbidden characters
	///     become <c>_</c>, at most 60 characters, no trailing dot or space, and never a reserved device name.
	/// </summary>
	/// <param name="name">A name a user gave.</param>
	public static string FolderName(string name)
	{
		var text = new string(name.Normalize(NormalizationForm.FormC)
			.Select(c => char.IsControl(c) || InvalidFileNameChars.Contains(c) ? '_' : c)
			.ToArray());
		if (text.Length > FolderLength)
			text = text[..(char.IsHighSurrogate(text[FolderLength - 1]) ? FolderLength - 1 : FolderLength)];
		text = text.TrimEnd('.', ' ');
		if (text.Length == 0) return "_";

		return DeviceNames.Contains(text.Split('.')[0].TrimEnd(' ')) ? "_" + text[..Math.Min(text.Length, 59)] : text;
	}

	/// <summary>
	///     Makes names unique, keeping their order: the first of equal ones keeps the name and later ones get
	///     <c> (1)</c>, <c> (2)</c>; a numbered name never takes one that another item has by itself.
	/// </summary>
	/// <param name="names">The names as they are.</param>
	/// <param name="numbered">Writes the number into a name; by default at its end.</param>
	public static IReadOnlyList<string> Unique(IReadOnlyList<string> names, Func<string, int, string>? numbered = null)
	{
		numbered ??= (name, number) => $"{name} ({number})";
		var reserved = new HashSet<string>(names, Names);
		var used = new HashSet<string>(Names);
		return
		[
			.. names.Select(name =>
			{
				if (used.Add(name)) return name;

				for (var number = 1;; number++)
				{
					var candidate = numbered(name, number);
					if (!reserved.Add(candidate)) continue;

					used.Add(candidate);
					return candidate;
				}
			})
		];
	}
}
