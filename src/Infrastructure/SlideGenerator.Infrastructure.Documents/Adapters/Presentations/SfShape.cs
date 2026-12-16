/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents
 * File: SfShape.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;
using SlideGenerator.Domain.Documents.Presentations;
using Syncfusion.Presentation;
using Paragraph = SlideGenerator.Domain.Documents.Presentations.Paragraph;
using Shape = SlideGenerator.Domain.Documents.Presentations.Shape;

namespace SlideGenerator.Infrastructure.Documents.Adapters.Presentations;

internal sealed class SfShape(IShape core) : Shape
{
	// Syncfusion's Shape.Left/Top/Width/Height are points (1 pt = 1/72 in), not EMU — verified by
	// comparing a shape's reported Left against its raw OOXML <a:off>/<a:chOff> EMU value (EMU / 12700 =
	// points). Convert points → pixels at 96 DPI (1 in = 96 px), the unit ReadOnlyShape.Bounds documents.
	private const float PixelsPerPoint = 96.0f / 72.0f;

	public override string Name => core.ShapeName;
	public override ShapeIdentifier Identifier => new(Name);
	public override string DisplayText => core.TextBody?.Text ?? string.Empty;

	public override bool HasImage => core is IPicture || core.Fill.FillType == FillType.Picture;

	public override RectangleF Bounds => new(
		(float)core.Left * PixelsPerPoint,
		(float)core.Top * PixelsPerPoint,
		(float)core.Width * PixelsPerPoint,
		(float)core.Height * PixelsPerPoint);

	public override IEnumerable<Paragraph> Paragraphs =>
		core.TextBody.Paragraphs.Select(paragraph => new SfParagraph(paragraph));

	public override int ParagraphCount => core.TextBody.Paragraphs.Count;

	public override Stream? OpenImage()
	{
		var bytes = GetOrSetImageData();
		return bytes == null ? null : new MemoryStream(bytes, false);
	}

	public override void SetImage(Stream image)
	{
		// Syncfusion only accepts byte[]: the single place a byte array is materialised.
		var length = image.CanSeek ? (int)(image.Length - image.Position) : 0;
		using var buffer = new MemoryStream(length);
		image.CopyTo(buffer);
		GetOrSetImageData(buffer.ToArray());
	}

	public override Paragraph AddParagraph(Paragraph source)
	{
		var paragraph = ((SfParagraph)source).Core.Clone();
		paragraph.TextParts.Clear();
		core.TextBody.Paragraphs.Insert(core.TextBody.Paragraphs.Count, paragraph);
		return new SfParagraph(paragraph);
	}

	public override void ClearParagraph()
	{
		core.TextBody.Paragraphs.Clear();
	}

	private byte[]? GetOrSetImageData(byte[]? imageBytes = null)
	{
		// Picture
		if (core is IPicture picture)
		{
			if (imageBytes != null)
				picture.ImageData = imageBytes;
			return picture.ImageData;
		}

		// BlipFill
		if (core.Fill.FillType == FillType.Picture)
		{
			if (imageBytes != null)
				core.Fill.PictureFill.ImageBytes = imageBytes;
			return core.Fill.PictureFill.ImageBytes;
		}

		return null;
	}
}