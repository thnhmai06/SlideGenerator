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
/// <param name="pictures">The pictures the presentation only names.</param>
internal sealed class OpenXmlSlide(
	SlidePart core,
	int index,
	SizeF size,
	ITemplateEngine templateEngine,
	LinkedPictures pictures) : Slide
{
	internal SlidePart Core { get; } = core;

	public override SlideIdentifier Identifier { get; } = new(index);

	public override SizeF Size { get; } = size;

	public override IEnumerable<Shape> Shapes => Flatten(Core.Slide?.CommonSlideData?.ShapeTree)
		.Select(element => new OpenXmlShape(element, Core, pictures));

	public override IReadOnlyList<TextBox> TextBoxes => WrittenParts(Core).Select(OpenXmlElement? (part) => part.RootElement)
		.Prepend(Core.Slide?.CommonSlideData?.ShapeTree)
		.SelectMany(OpenXmlTextBox.In).ToList();

	public override TextBox? Notes
	{
		get
		{
			// A notes page also shows the slide, a header and a number; what the speaker wrote is its body.
			var body = Core.NotesSlidePart?.NotesSlide?.Descendants<P.PlaceholderShape>()
				.FirstOrDefault(placeholder => placeholder.Type?.Value == P.PlaceholderValues.Body)
				?.Ancestors<P.Shape>().FirstOrDefault()?.TextBody;
			return body is null ? null : new OpenXmlTextBox(body);
		}
	}

	public override IReadOnlyList<string> Uncopyable => SlideCopier.FindUncopyable(Core);

	public override IReadOnlyList<string> Placeholders => Scan(TextBoxes);

	public override IReadOnlyList<string> NotePlaceholders => Notes is { } notes ? Scan([notes]) : [];

	private List<string> Scan(IEnumerable<TextBox> boxes)
	{
		return boxes.SelectMany(box => templateEngine.ScanPlaceholders(box.DisplayText)).Distinct(StringComparer.Ordinal)
			.ToList();
	}

	/// <summary>
	///     The parts beside the slide that hold text of it: the charts with the boxes drawn on them, and the SmartArt
	///     graphics, each once as data and once as the drawing PowerPoint shows until someone edits it.
	/// </summary>
	internal static IEnumerable<OpenXmlPart> WrittenParts(SlidePart slide)
	{
		foreach (var part in slide.Parts.Select(pair => pair.OpenXmlPart))
			switch (part)
			{
				case ChartPart chart:
					yield return chart;
					if (chart.ChartDrawingPart is { } drawing) yield return drawing;
					break;
				case DiagramDataPart or DiagramPersistLayoutPart:
					yield return part;
					break;
			}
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

	/// <summary>Compares the position of the slides and the frames of their shapes and their texts.</summary>
	public override bool Equals(ReadOnlySlide? other)
	{
		return other is OpenXmlSlide && Identifier == other.Identifier
		                             && Shapes.Select(shape => shape.Bounds)
			                             .SequenceEqual(other.Shapes.Select(shape => shape.Bounds))
		                             && TextBoxes.Select(box => box.DisplayText)
			                             .SequenceEqual(other.TextBoxes.Select(box => box.DisplayText));
	}
}