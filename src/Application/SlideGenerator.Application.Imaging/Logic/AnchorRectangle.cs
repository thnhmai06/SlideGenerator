/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Imaging
 * File: AnchorRectangle.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */
using System.Drawing;
using System.Numerics;
using Math = System.Math;
using SlideGenerator.Shared;

namespace SlideGenerator.Application.Imaging.Logic;

/// <summary>
///     Computes the crop rectangle of an anchor-based crop.
/// </summary>
public static class AnchorRectangle
{
	/// <summary>
	///     Calculates an anchored rectangle of the specified size inside the source image.
	/// </summary>
	public static Rectangle Calculate(
		Size sourceSize, Size cropSize,
		Point? anchorPoint = null, Vector2? pivot = null)
	{
		if (sourceSize.Width <= 0 || sourceSize.Height <= 0)
			throw new ArgumentOutOfRangeException(nameof(sourceSize),
				"The source size must have positive width and height.");
		if (cropSize.Width <= 0 || cropSize.Height <= 0)
			throw new ArgumentOutOfRangeException(nameof(cropSize),
				"The crop size must have positive width and height.");

		anchorPoint ??= sourceSize.CenterPoint();
		pivot ??= new Vector2(0.5f, 0.5f);

		var imageBounds = new Rectangle(Point.Empty, sourceSize);
		var boundedSize = new Size(
			Math.Min(cropSize.Width, imageBounds.Width),
			Math.Min(cropSize.Height, imageBounds.Height));

		var x = (int)MathF.Round(anchorPoint.Value.X - boundedSize.Width * pivot.Value.X);
		var y = (int)MathF.Round(anchorPoint.Value.Y - boundedSize.Height * pivot.Value.Y);

		return new Rectangle(x, y, boundedSize.Width, boundedSize.Height).ClampIn(imageBounds);
	}
}
