/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents
 * File: OpenXmlShape.cs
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
using SlideFiller.Domain.Documents.Presentations;
using A = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;

namespace SlideFiller.Infrastructure.Documents.Adapters.Presentations;

/// <summary>A shape, picture, connector or graphic frame of a slide.</summary>
/// <param name="core">The element of the shape.</param>
/// <param name="owner">The part the element is in, which holds its relationships.</param>
internal sealed class OpenXmlShape(OpenXmlElement core, OpenXmlPart owner) : Shape
{
	public override string Name =>
		core.FirstChild?.GetFirstChild<P.NonVisualDrawingProperties>()?.Name?.Value ?? string.Empty;

	public override ShapeIdentifier Identifier => new(Name);

	public override RectangleF Bounds => ShapeFrame.Find(core, owner);

	public override bool HasImage => Fill != null;

	private OpenXmlElement? Fill => core is P.Picture picture
		? picture.BlipFill
		: core.GetFirstChild<P.ShapeProperties>()?.GetFirstChild<A.BlipFill>();

	public override Stream? OpenImage()
	{
		if (Fill?.GetFirstChild<A.Blip>()?.Embed?.Value is not { } id || !owner.TryGetPartById(id, out var part))
			return null;

		var content = new MemoryStream();
		using (var stream = part.GetStream(FileMode.Open, FileAccess.Read))
		{
			stream.CopyTo(content);
		}

		content.Position = 0;
		return content;
	}

	public override void SetImage(Stream image)
	{
		if (Fill is not { } fill) return;

		var blip = fill.GetFirstChild<A.Blip>() ?? fill.PrependChild(new A.Blip());
		var replaced = Relationships.In(blip).ToList();

		// The old picture may be shared with other slides, so the new one is another part.
		var part = owner.AddNewPart<ImagePart>(GetContentType(image));
		part.FeedData(image);
		blip.Embed = owner.GetIdOfPart(part);
		blip.Link = null;
		// The extensions describe the old picture: its SVG original, which PowerPoint would show instead, or its effects.
		blip.RemoveAllChildren<A.BlipExtensionList>();
		// The new picture already has the shape's proportions; the crop of the old one would cut it again.
		fill.RemoveAllChildren<A.SourceRectangle>();
		if (fill.GetFirstChild<A.Stretch>() is { } stretch) stretch.FillRectangle = new A.FillRectangle();

		var used = Relationships.In(owner.RootElement!).ToHashSet();
		foreach (var id in replaced.Where(id => !used.Contains(id)))
			if (owner.TryGetPartById(id, out _)) owner.DeletePart(id);
			else if (owner.ExternalRelationships.Any(link => link.Id == id)) owner.DeleteExternalRelationship(id);
	}

	private static string GetContentType(Stream image)
	{
		var first = image.ReadByte();
		image.Position--;
		return first == 0xFF ? "image/jpeg" : "image/png";
	}
}