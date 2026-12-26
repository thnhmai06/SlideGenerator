/*
 * Copyright (C) 2027 Mai Thành (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents
 * File: FontCoverage.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideFiller.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.IO.Compression;
using System.Text;
using System.Xml;
using SkiaSharp;
using Syncfusion.Office;

namespace SlideFiller.Infrastructure.Documents.Services;

/// <summary>Tells whether the fonts a presentation names can draw its texts without a fallback font.</summary>
internal static class FontCoverage
{
	private const string Drawing = "http://schemas.openxmlformats.org/drawingml/2006/main";

	private static readonly SKFontStyle[] Styles =
		[SKFontStyle.Normal, SKFontStyle.Bold, SKFontStyle.Italic, SKFontStyle.BoldItalic];

	/// <summary>
	///     Whether every font has every character that one of the fallback fonts is for. Which font a character is written
	///     in is not looked at, so the answer can be no for a presentation that needs none.
	/// </summary>
	/// <param name="content">The presentation file.</param>
	/// <param name="fallbacks">The fallback fonts with the characters they are for.</param>
	/// <param name="substitute">The font used in place of one this machine lacks.</param>
	public static bool IsComplete(Stream content, IEnumerable<FallbackFont> fallbacks, string substitute)
	{
		var (fonts, characters) = Read(content);
		var ranges = fallbacks.Select(font => (Start: font.StartUnicodeRange, End: font.EndUnicodeRange)).ToList();
		var text = string.Concat(characters.Where(rune =>
			ranges.Exists(range => rune.Value >= range.Start && rune.Value <= range.End)));
		return text.Length == 0 || fonts.Append(substitute).All(font => CanDraw(font, text));
	}

	private static bool CanDraw(string font, string text)
	{
		foreach (var style in Styles)
		{
			// For a missing font this is the one the system puts in its place.
			using var typeface = SKTypeface.FromFamilyName(font, style);
			if (!typeface.ContainsGlyphs(text)) return false;
		}

		return true;
	}

	private static (HashSet<string> Fonts, HashSet<Rune> Characters) Read(Stream content)
	{
		var fonts = new HashSet<string>();
		var characters = new HashSet<Rune>();
		using var zip = new ZipArchive(content, ZipArchiveMode.Read, true);
		foreach (var entry in zip.Entries.Where(entry => entry.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)))
		{
			using var stream = entry.Open();
			using var reader = XmlReader.Create(stream);
			while (reader.Read())
				if (reader.NodeType == XmlNodeType.Text) characters.UnionWith(reader.Value.EnumerateRunes());
				else if (reader.NodeType == XmlNodeType.Element && reader.NamespaceURI == Drawing)
					switch (reader.LocalName)
					{
						case "buChar" when reader.GetAttribute("char") is { } bullet:
							characters.UnionWith(bullet.EnumerateRunes());
							break;
						// A name that starts with a plus stands for a font of the theme, which is read there.
						case "latin" or "ea" or "cs" or "sym"
							when reader.GetAttribute("typeface") is { Length: > 0 } font && font[0] != '+':
							fonts.Add(font);
							break;
					}
		}

		return (fonts, characters);
	}
}
