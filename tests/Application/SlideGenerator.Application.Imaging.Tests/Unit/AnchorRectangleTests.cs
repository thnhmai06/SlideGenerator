/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Imaging.Tests
 * File: AnchorRectangleTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;
using System.Numerics;
using FluentAssertions;
using SlideGenerator.Application.Imaging.Logic;
using Xunit;

namespace SlideGenerator.Application.Imaging.Tests.Unit;

/// <summary>
///     Unit tests for <see cref="AnchorRectangle" />.
/// </summary>
public sealed class AnchorRectangleTests
{
	#region CalculateAnchoredRectangle

	/// <summary>
	///     Verifies that default anchor (image center) and default pivot (0.5,0.5) produce
	///     a rectangle centered in the source image.
	/// </summary>
	[Fact]
	public void CalculateAnchoredRectangle_DefaultAnchorAndPivot_CentersRoiInImage()
	{
		// 300×200 image, 100×100 crop
		// anchor = (150,100), pivot=(0.5,0.5): x=150-50=100, y=100-50=50
		var result = AnchorRectangle.Calculate(new Size(300, 200), new Size(100, 100));

		result.Should().Be(new Rectangle(100, 50, 100, 100));
	}

	/// <summary>
	///     Verifies that when crop size exceeds source dimensions, the output is clamped to source bounds.
	/// </summary>
	[Fact]
	public void CalculateAnchoredRectangle_CropLargerThanSource_ClampedToSourceBounds()
	{
		// 50×50 image, 200×200 crop → bounded to 50×50
		var result = AnchorRectangle.Calculate(new Size(50, 50), new Size(200, 200));

		result.Width.Should().Be(50);
		result.Height.Should().Be(50);
		result.X.Should().BeGreaterThanOrEqualTo(0);
		result.Y.Should().BeGreaterThanOrEqualTo(0);
	}

	/// <summary>
	///     Verifies that an anchor near the top-left edge causes ClampIn to shift the rectangle
	///     into the image rather than going negative.
	/// </summary>
	[Fact]
	public void CalculateAnchoredRectangle_AnchorNearTopLeft_ClampedIntoImage()
	{
		// anchor=(10,10), pivot=(0.5,0.5), crop=100×100: raw x=10-50=-40 → clamped to 0
		var result = AnchorRectangle.Calculate(
			new Size(300, 200), new Size(100, 100),
			new Point(10, 10));

		result.X.Should().Be(0);
		result.Y.Should().Be(0);
		result.Width.Should().Be(100);
		result.Height.Should().Be(100);
	}

	/// <summary>
	///     Verifies that pivot (0,0) places the top-left of the crop rectangle at the anchor point.
	/// </summary>
	[Fact]
	public void CalculateAnchoredRectangle_ZeroPivot_TopLeftAtAnchor()
	{
		// anchor=(50,40), pivot=(0,0): x=50, y=40 (no offset)
		var result = AnchorRectangle.Calculate(
			new Size(300, 200), new Size(80, 60),
			new Point(50, 40),
			Vector2.Zero);

		result.X.Should().Be(50);
		result.Y.Should().Be(40);
	}

	/// <summary>
	///     Verifies that pivot (1,1) places the bottom-right of the crop rectangle at the anchor point.
	/// </summary>
	[Fact]
	public void CalculateAnchoredRectangle_UnitPivot_BottomRightAtAnchor()
	{
		// anchor=(180,140), pivot=(1,1), crop=80×60: x=round(180-80)=100, y=round(140-60)=80
		var result = AnchorRectangle.Calculate(
			new Size(300, 200), new Size(80, 60),
			new Point(180, 140),
			Vector2.One);

		result.X.Should().Be(100);
		result.Y.Should().Be(80);
		result.Width.Should().Be(80);
		result.Height.Should().Be(60);
	}

	/// <summary>
	///     Verifies that a zero crop size is rejected, since the aspect ratio of an empty crop is
	///     undefined and would otherwise produce an invalid rectangle for <c>VipsImage.Crop</c>.
	/// </summary>
	[Fact]
	public void CalculateAnchoredRectangle_ZeroCropSize_ThrowsArgumentOutOfRangeException()
	{
		var act = () => AnchorRectangle.Calculate(new Size(300, 200), new Size(0, 0));

		act.Should().Throw<ArgumentOutOfRangeException>()
			.Which.ParamName.Should().Be("cropSize");
	}

	#endregion
}
