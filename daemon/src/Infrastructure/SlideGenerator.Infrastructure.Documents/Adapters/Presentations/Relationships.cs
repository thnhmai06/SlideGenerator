/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents
 * File: Relationships.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using DocumentFormat.OpenXml;

namespace SlideGenerator.Infrastructure.Documents.Adapters.Presentations;

/// <summary>Finds the relationships that the XML of a part refers to.</summary>
internal static class Relationships
{
	private const string Namespace = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

	/// <summary>Gets the relationship ids named by <paramref name="element" /> and everything in it.</summary>
	public static IEnumerable<string> In(OpenXmlElement element)
	{
		return element.Descendants().Prepend(element).SelectMany(Of);
	}

	/// <summary>Gets the relationship ids named by <paramref name="element" /> itself.</summary>
	public static IEnumerable<string> Of(OpenXmlElement element)
	{
		return element.GetAttributes()
			.Where(attribute => attribute.NamespaceUri == Namespace && !string.IsNullOrEmpty(attribute.Value))
			.Select(attribute => attribute.Value!);
	}
}
