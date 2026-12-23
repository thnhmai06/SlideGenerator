/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents
 * File: OpenXmlSlide.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using SlideFiller.Application.Documents.Ports;
using SlideFiller.Domain.Documents.Presentations;
using P = DocumentFormat.OpenXml.Presentation;

namespace SlideFiller.Infrastructure.Documents.Adapters.Presentations;

/// <summary>A slide of an open presentation.</summary>
/// <param name="core">The part of the slide.</param>
/// <param name="index">The 1-based position of the slide.</param>
/// <param name="size">The size of every slide of the presentation.</param>
/// <param name="templateEngine">Finds the placeholders in the texts.</param>
internal sealed class OpenXmlSlide(SlidePart core, int index, SizeF size, ITemplateEngine templateEngine) : Slide
{
	internal SlidePart Core { get; } = core;

	public override SlideIdentifier Identifier { get; } = new(index);

	public override SizeF Size { get; } = size;

	public override IEnumerable<Shape> Shapes => Flatten(Core.Slide?.CommonSlideData?.ShapeTree)
		.Select(element => new OpenXmlShape(element, Core));

	public override Shape? Notes
	{
		get
		{
			// A notes page also shows the slide, a header and a number; what the speaker wrote is its body.
			var body = Core.NotesSlidePart?.NotesSlide?.Descendants<P.PlaceholderShape>()
				.FirstOrDefault(placeholder => placeholder.Type?.Value == P.PlaceholderValues.Body)
				?.Ancestors<P.Shape>().FirstOrDefault();
			return body is null ? null : new OpenXmlShape(body, Core.NotesSlidePart!);
		}
	}

	public override IReadOnlyList<string> Uncopyable => SlideCopier.FindUncopyable(Core);

	public override IReadOnlyList<string> Placeholders => (Notes is { } notes ? Shapes.Append(notes) : Shapes)
		.SelectMany(shape => templateEngine.ScanPlaceholders(shape.DisplayText))
		.Distinct(StringComparer.Ordinal)
		.ToList();

	public override IReadOnlyList<string> CommentPlaceholders => CommentTexts.Of(Core)
		.SelectMany(templateEngine.ScanPlaceholders)
		.Distinct(StringComparer.Ordinal)
		.ToList();

	public override void FillComments(Func<string, string> fill)
	{
		CommentTexts.Fill(Core, fill);
	}

	/// <summary>
	///     Walks into groups, so a shape inside one is found by its name like any other. A shape that newer versions of
	///     PowerPoint write in two forms is read from the first one, the form they show.
	/// </summary>
	private static IEnumerable<OpenXmlElement> Flatten(OpenXmlElement? container)
	{
		foreach (var element in container?.ChildElements ?? default)
			switch (element)
			{
				case P.GroupShape:
					foreach (var nested in Flatten(element)) yield return nested;
					break;
				case AlternateContent:
					foreach (var nested in Flatten(element.GetFirstChild<AlternateContentChoice>()))
						yield return nested;
					break;
				case P.Shape or P.Picture or P.ConnectionShape or P.GraphicFrame:
					yield return element;
					break;
			}
	}

	/// <summary>Compares the position of the slides and the frames and texts of their shapes.</summary>
	public override bool Equals(ReadOnlySlide? other)
	{
		return other is OpenXmlSlide && Identifier == other.Identifier
		                             && Shapes.Select(Describe).SequenceEqual(other.Shapes.Select(Describe));

		static (RectangleF, string) Describe(ReadOnlyShape shape)
		{
			return (shape.Bounds, shape.DisplayText);
		}
	}
}