/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Updates
 * File: ReleaseNotes.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Globalization;

namespace SlideFiller.Domain.Updates;

/// <summary>Reads release notes written in the Keep a Changelog format.</summary>
public static class ReleaseNotes
{
	/// <summary>Reads the date and the groups of the notes; anything else is left out.</summary>
	/// <param name="markdown">The notes.</param>
	/// <returns>A release holding the date and the lists; its version and size are not set.</returns>
	public static Release Parse(string? markdown)
	{
		DateTimeOffset? date = null;
		var groups = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
		{
			["Added"] = [], ["Changed"] = [], ["Deprecated"] = [], ["Removed"] = [], ["Fixed"] = [], ["Security"] = []
		};
		List<string>? group = null;
		var open = false; // whether the next line may continue the last entry
		var nested = false;

		foreach (var line in (markdown ?? string.Empty).Split('\n'))
		{
			var text = line.Trim();
			var bullet = text.StartsWith("- ") || text.StartsWith("* ");

			if (text.Length == 0)
			{
				open = false;
			}
			else if (text.StartsWith('#'))
			{
				group = text.StartsWith("### ") ? groups.GetValueOrDefault(text[4..].Trim()) : null;
				open = false;
			}
			else if (text.StartsWith("Date:") && DateTimeOffset.TryParseExact(text[5..].Trim(), "yyyy-MM-dd",
				         CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
			{
				date = parsed;
				open = false;
			}
			else if (bullet && !char.IsWhiteSpace(line[0]))
			{
				group?.Add(text[2..].Trim());
				open = group is not null;
				nested = false;
			}
			else if (bullet)
			{
				nested = true;
			}
			else if (open && !nested)
			{
				group![^1] = $"{group[^1]} {text}";
			}
		}

		return new Release
		{
			Date = date,
			Added = groups["Added"],
			Changed = groups["Changed"],
			Deprecated = groups["Deprecated"],
			Removed = groups["Removed"],
			Fixed = groups["Fixed"],
			Security = groups["Security"]
		};
	}
}
