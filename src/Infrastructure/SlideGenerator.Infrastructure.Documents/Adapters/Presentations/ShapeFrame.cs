/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents
 * File: ShapeFrame.cs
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
using A = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;

namespace SlideGenerator.Infrastructure.Documents.Adapters.Presentations;

/// <summary>Finds where a shape is on its slide, in pixels at 96 DPI.</summary>
internal static class ShapeFrame
{
	private const double EmuPerPixel = 9525;

	/// <summary>
	///     Gets the frame of a shape. The file gives it relative to the group the shape is in, and leaves it out for a
	///     placeholder placed by the layout or the master.
	/// </summary>
	/// <param name="shape">The element of the shape.</param>
	/// <param name="owner">The part the element is in.</param>
	public static RectangleF Find(OpenXmlElement shape, OpenXmlPart owner)
	{
		if ((Own(shape) ?? Inherited(shape, owner)) is not { } frame) return RectangleF.Empty;

		var (x, y, width, height) = frame;
		foreach (var group in shape.Ancestors<P.GroupShape>())
		{
			if (group.GroupShapeProperties?.TransformGroup is not
			    {
				    Offset: { } offset, Extents: { } extents, ChildOffset: { } childOffset, ChildExtents: { } childExtents
			    }) continue;

			var scaleX = Scale(extents.Cx, childExtents.Cx);
			var scaleY = Scale(extents.Cy, childExtents.Cy);
			x = (offset.X ?? 0) + (x - (childOffset.X ?? 0)) * scaleX;
			y = (offset.Y ?? 0) + (y - (childOffset.Y ?? 0)) * scaleY;
			width *= scaleX;
			height *= scaleY;
		}

		return new RectangleF((float)(x / EmuPerPixel), (float)(y / EmuPerPixel), (float)(width / EmuPerPixel),
			(float)(height / EmuPerPixel));
	}

	private static double Scale(Int64Value? extent, Int64Value? childExtent)
	{
		return childExtent?.Value is null or 0 ? 1 : (extent?.Value ?? 0) / (double)childExtent.Value;
	}

	private static (double X, double Y, double Width, double Height)? Own(OpenXmlElement shape)
	{
		var (offset, extents) = shape is P.GraphicFrame graphic
			? (graphic.Transform?.Offset, graphic.Transform?.Extents)
			: shape.GetFirstChild<P.ShapeProperties>()?.Transform2D is { } transform
				? (transform.Offset, transform.Extents)
				: (null, null);
		return offset is null || extents is null
			? null
			: (offset.X ?? 0, offset.Y ?? 0, extents.Cx ?? 0, extents.Cy ?? 0);
	}

	#region Placeholders

	private static (double X, double Y, double Width, double Height)? Inherited(OpenXmlElement shape, OpenXmlPart owner)
	{
		if (PlaceholderOf(shape) is not { } placeholder) return null;

		if (owner is NotesSlidePart notes)
			return Own(FindByType(notes.NotesMasterPart?.NotesMaster?.CommonSlideData, placeholder));

		// A layout is matched by index, its master by type: that is how PowerPoint links the three.
		var layout = (owner as SlidePart)?.SlideLayoutPart;
		var parent = FindByIndex(layout?.SlideLayout?.CommonSlideData, placeholder)
		             ?? FindByType(layout?.SlideLayout?.CommonSlideData, placeholder);
		return (parent is null ? null : Own(parent))
		       ?? Own(FindByType(layout?.SlideMasterPart?.SlideMaster?.CommonSlideData,
			       (parent is null ? null : PlaceholderOf(parent)) ?? placeholder));

		static (double, double, double, double)? Own(OpenXmlElement? element)
		{
			return element is null ? null : ShapeFrame.Own(element);
		}
	}

	private static OpenXmlElement? FindByIndex(P.CommonSlideData? slide, P.PlaceholderShape placeholder)
	{
		return slide?.ShapeTree?.ChildElements.FirstOrDefault(element =>
			PlaceholderOf(element) is { } other && (other.Index?.Value ?? 0) == (placeholder.Index?.Value ?? 0));
	}

	private static OpenXmlElement? FindByType(P.CommonSlideData? slide, P.PlaceholderShape placeholder)
	{
		return slide?.ShapeTree?.ChildElements.FirstOrDefault(element =>
			PlaceholderOf(element) is { } other && RoleOf(other) == RoleOf(placeholder));
	}

	private static P.PlaceholderShape? PlaceholderOf(OpenXmlElement element)
	{
		return element.FirstChild?.GetFirstChild<P.ApplicationNonVisualDrawingProperties>()
			?.GetFirstChild<P.PlaceholderShape>();
	}

	/// <summary>Gets the type of the master placeholder a type follows: every kind of content follows the body.</summary>
	private static P.PlaceholderValues RoleOf(P.PlaceholderShape placeholder)
	{
		var type = placeholder.Type?.Value ?? P.PlaceholderValues.Object;
		if (type == P.PlaceholderValues.CenteredTitle) return P.PlaceholderValues.Title;
		return type == P.PlaceholderValues.Title || type == P.PlaceholderValues.DateAndTime
		                                         || type == P.PlaceholderValues.Footer
		                                         || type == P.PlaceholderValues.Header
		                                         || type == P.PlaceholderValues.SlideNumber
		                                         || type == P.PlaceholderValues.SlideImage
			? type
			: P.PlaceholderValues.Body;
	}

	#endregion
}
