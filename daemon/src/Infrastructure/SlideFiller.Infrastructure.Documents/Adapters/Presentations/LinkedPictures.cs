/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents
 * File: LinkedPictures.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml.Packaging;

namespace SlideFiller.Infrastructure.Documents.Adapters.Presentations;

/// <summary>
///     The pictures a presentation only names: each is one image part that holds a marker, shared by every shape that
///     shows it.
/// </summary>
/// <param name="document">The presentation that holds the parts.</param>
internal sealed partial class LinkedPictures(PresentationDocument document)
{
	private const string Prefix = "sf-picture:";

	/// <summary>More bytes than any marker has: the longest names a SHA-512 in hex.</summary>
	public const int Longest = 150;

	private Dictionary<string, ImagePart>? _parts;

	/// <summary>Gets the picture a marker names, or <see langword="null" /> when the content is not a marker.</summary>
	/// <param name="content">The content of a part.</param>
	public static string? Read(Stream content)
	{
		var buffer = new byte[Longest];
		var length = content.ReadAtLeast(buffer, buffer.Length, false);
		var text = Encoding.ASCII.GetString(buffer, 0, length);
		return text.StartsWith(Prefix, StringComparison.Ordinal) && IsName(text[Prefix.Length..])
			? text[Prefix.Length..]
			: null;
	}

	/// <summary>Gives <paramref name="owner" /> the part of a picture and returns the id it has there.</summary>
	/// <param name="owner">The part whose shape shows the picture.</param>
	/// <param name="picture">The file name of the picture.</param>
	public string Attach(OpenXmlPart owner, string picture)
	{
		if (!IsName(picture)) throw new ArgumentException($"Not the name of a picture: {picture}", nameof(picture));

		_parts ??= Scan();
		if (_parts.TryGetValue(picture, out var part) && IsAttached(part))
		{
			if (owner.Parts.All(pair => pair.OpenXmlPart != part)) owner.AddPart(part);
			return owner.GetIdOfPart(part);
		}

		part = owner.AddNewPart<ImagePart>(picture.EndsWith(".jpg", StringComparison.Ordinal)
			? "image/jpeg"
			: "image/png");
		using (var content = new MemoryStream(Encoding.ASCII.GetBytes(Prefix + picture)))
		{
			part.FeedData(content);
		}

		_parts[picture] = part;
		return owner.GetIdOfPart(part);
	}

	/// <summary>A part is destroyed with the last slide that used it, and then throws on any use.</summary>
	public static bool IsAttached(OpenXmlPart part)
	{
		try
		{
			// Not GetParentParts, which walks the whole file.
			_ = part.OpenXmlPackage;
			return true;
		}
		catch (InvalidOperationException)
		{
			return false;
		}
	}

	// Once for each opened file; afterwards the parts are known.
	private Dictionary<string, ImagePart> Scan()
	{
		var parts = new Dictionary<string, ImagePart>();
		foreach (var part in document.PresentationPart!.SlideParts.SelectMany(slide => slide.ImageParts))
		{
			using var content = part.GetStream(FileMode.Open, FileAccess.Read);
			if (Read(content) is { } picture) parts.TryAdd(picture, part);
		}

		return parts;
	}

	private static bool IsName(string picture)
	{
		return Name().IsMatch(picture);
	}

	[GeneratedRegex(@"^[0-9A-Za-z_-]{1,128}\.(jpg|png)\z")]
	private static partial Regex Name();
}
