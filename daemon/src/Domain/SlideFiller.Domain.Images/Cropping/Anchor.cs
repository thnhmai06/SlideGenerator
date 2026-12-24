/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Images
 * File: Anchor.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Numerics;

namespace SlideFiller.Domain.Images.Cropping;

/// <summary>
///     Configures an anchor-point-based ROI crop.
/// </summary>
/// <remarks>
///     <para>
///         <b>Coordinate system</b>: <c>(0, 0)</c> is the origin of the chosen <see cref="Type" />;
///         1 unit equals the natural scale of that anchor type (see <see cref="Type" /> docs).
///     </para>
///     <para>
///         <b>Pivot</b>: determines where in the resulting crop rectangle the resolved anchor point lands
///         (0 = left/top edge, 1 = right/bottom edge of the crop region).
///     </para>
/// </remarks>
public sealed record AnchorOption : RoiOption
{
	/// <inheritdoc />
	public override RoiMode Mode => RoiMode.Anchor;

	/// <summary>Gets the anchor type that determines the origin and scale.</summary>
	public AnchorType Type { get; init; } = AnchorType.Image;

	/// <summary>
	///     Gets the offset from the anchor origin, expressed in anchor-type units.
	///     Defaults to <c>(0, 0)</c> — the origin itself.
	/// </summary>
	public Vector2 Ratio { get; init; } = Vector2.Zero;

	/// <summary>
	///     Gets the pivot point within the crop rectangle where the anchor lands.
	///     Defaults to <c>(0.5, 0.5)</c> — the center of the crop.
	/// </summary>
	public Vector2 Pivot { get; init; } = new(0.5f, 0.5f);
}

/// <summary>
///     Specifies which point on the subject to use as the anchor for ROI calculation.
/// </summary>
public enum AnchorType : byte
{
	/// <summary>
	///     Image center. Origin = image center; unit X = image width, unit Y = image height.
	///     <c>(0, 0)</c> = center, <c>(-0.5, -0.5)</c> = top-left, <c>(0.5, 0.5)</c> = bottom-right.
	/// </summary>
	Image,

	/// <summary>
	///     Face bounding-box center. Origin = FaceCenter; unit X = rect.Width, unit Y = rect.Height.
	/// </summary>
	Face,

	/// <summary>
	///     Eye midpoint. Origin = EyesCenter; unit = <c>dist(leftEye, rightEye)</c> for both axes.
	///     <c>(-0.5, 0)</c> = left eye, <c>(0.5, 0)</c> = right eye.
	/// </summary>
	Eyes,

	/// <summary>
	///     Nose landmark. Origin = Nose tip; unit X = face rect.Width, unit Y = face rect.Height.
	/// </summary>
	Nose,

	/// <summary>
	///     Mouth midpoint. Origin = MouthCenter; unit = <c>dist(leftMouth, rightMouth)</c> for both axes.
	///     <c>(-0.5, 0)</c> = left corner, <c>(0.5, 0)</c> = right corner.
	/// </summary>
	Mouth,

	/// <summary>The person's own left eye, on the right of the picture.</summary>
	LeftEye,

	/// <summary>The person's own right eye, on the left of the picture.</summary>
	RightEye,

	/// <summary>The person's own left corner of the mouth, on the right of the picture.</summary>
	LeftMouth,

	/// <summary>The person's own right corner of the mouth, on the left of the picture.</summary>
	RightMouth
}