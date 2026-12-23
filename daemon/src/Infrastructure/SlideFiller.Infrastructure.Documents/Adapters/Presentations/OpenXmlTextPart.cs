/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents
 * File: OpenXmlTextPart.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.RegularExpressions;
using System.Xml;
using DocumentFormat.OpenXml;
using SlideFiller.Domain.Documents.Presentations;
using A = DocumentFormat.OpenXml.Drawing;
using A14 = DocumentFormat.OpenXml.Office2010.Drawing;

namespace SlideFiller.Infrastructure.Documents.Adapters.Presentations;

/// <summary>
///     A run, a line break (read as a vertical tab), a field such as the slide number, or an equation (read as one object
///     character, so that it keeps its place between the texts).
/// </summary>
internal sealed partial class OpenXmlTextPart(OpenXmlElement element) : TextPart
{
	private List<OpenXmlElement> _elements = [element];

	/// <summary>The element that carries the format of this part.</summary>
	internal OpenXmlElement Core => _elements[0];

	/// <summary>Gets or sets the text. A new line in it becomes a line break, as a run cannot hold one.</summary>
	public override string Text
	{
		get => string.Concat(_elements.Select(TextOf));
		set
		{
			// An unchanged field stays a field, so a copied slide number keeps counting.
			if (value == Text) return;

			var format = Core.GetFirstChild<A.RunProperties>();
			var elements = new List<OpenXmlElement>();
			foreach (var line in LineBreak.Split(value))
			{
				if (elements.Count > 0) elements.Add(Formatted(new A.Break(), format));
				var run = Formatted(new A.Run(), format);
				run.Append(new A.Text(Clean(line)));
				elements.Add(run);
			}

			foreach (var added in elements) Core.InsertBeforeSelf(added);
			foreach (var old in _elements) old.Remove();
			_elements = elements;
		}
	}

	[GeneratedRegex(@"\r\n|[\r\n\v]")] private static partial Regex LineBreak { get; }

	internal static bool IsTextPart(OpenXmlElement element)
	{
		return element is A.Run or A.Break or A.Field or AlternateContent or A14.TextMath;
	}

	internal static string TextOf(OpenXmlElement element)
	{
		return element switch
		{
			A.Break => "\v",
			AlternateContent or A14.TextMath => "\uFFFC",
			_ => element.GetFirstChild<A.Text>()?.Text ?? string.Empty
		};
	}

	/// <summary>Drops the control characters that a cell can hold but XML cannot; one would make every save fail.</summary>
	internal static string Clean(string text)
	{
		return string.Concat(text.EnumerateRunes()
			.Where(rune => !rune.IsBmp || XmlConvert.IsXmlChar((char)rune.Value)));
	}

	private static OpenXmlElement Formatted(OpenXmlElement target, A.RunProperties? format)
	{
		if (format != null) target.Append(format.CloneNode(true));
		return target;
	}
}