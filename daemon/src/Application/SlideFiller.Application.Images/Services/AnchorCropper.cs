/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Images
 * File: AnchorCropper.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;
using System.Numerics;
using SlideFiller.Application.Images.Logic;
using SlideFiller.Application.Images.Ports;
using SlideFiller.Domain.Images;
using SlideFiller.Domain.Images.Cropping;
using SlideFiller.Domain.Images.Faces;
using SlideFiller.Shared;

namespace SlideFiller.Application.Images.Services;

/// <summary>
///     Performs anchor-based image cropping, optionally using face detection to locate the anchor point.
/// </summary>
internal interface IAnchorCropper
{
	/// <summary>
	///     Crops <paramref name="image" /> to <paramref name="targetSize" /> using the anchor strategy
	///     defined by <paramref name="option" />.
	/// </summary>
	/// <param name="image">Source image. Not modified.</param>
	/// <param name="targetSize">Desired output dimensions.</param>
	/// <param name="option">Anchor strategy and pivot.</param>
	/// <returns>
	///     A new <see cref="Image" />, or <see langword="null" /> if the anchor could not be resolved
	///     (e.g., no face detected for a face-based anchor).
	/// </returns>
	ValueTask<Image?> CropAsync(Image image, Size targetSize, AnchorOption option);
}

/// <summary>
///     Implements <see cref="IAnchorCropper" /> using geometry helpers and
///     <see cref="IFaceDetector" /> for face-based anchor resolution.
///     Source images are never mutated; all operations return new instances.
/// </summary>
internal sealed class AnchorCropper(IFaceDetector faceDetector) : IAnchorCropper
{
	/// <inheritdoc />
	public async ValueTask<Image?> CropAsync(Image image, Size targetSize, AnchorOption option)
	{
		if (targetSize.Width <= 0 || targetSize.Height <= 0) return null;

		var sourceSize = new Size(image.Metadata.Size.Width, image.Metadata.Size.Height);

		if (option.Type == AnchorType.Image)
			return CropAndResize(image, sourceSize, targetSize,
				ResolveImageAnchor(sourceSize, option.Ratio), option.Pivot);

		var faces = (await faceDetector.DetectAsync(image).ConfigureAwait(false)).Select(f => f.Face).ToList();
		if (faces.Count == 0) return null;

		var point = TryResolveAnchorPoint(option, faces);
		return point.HasValue
			? CropAndResize(image, sourceSize, targetSize, point.Value, option.Pivot)
			: null;
	}

	#region Geometry helpers

	/// <summary>
	///     Crops the largest area of the source with the target aspect ratio around the anchor, and
	///     resizes it to the target only when it is larger (a smaller window is never enlarged).
	/// </summary>
	private static Image CropAndResize(Image source, Size sourceSize, Size targetSize, Point anchor, Vector2 pivot)
	{
		var window = sourceSize.GetMaxAspectSize(targetSize);
		var roi = AnchorRectangle.Calculate(sourceSize, window, anchor, pivot);
		var cropped = source.Crop(roi);
		if (window.Width <= targetSize.Width && window.Height <= targetSize.Height) return cropped;
		using (cropped)
		{
			return cropped.Resize(targetSize);
		}
	}

	/// <summary>
	///     Calculates an anchor point relative to the image dimensions using a ratio.
	/// </summary>
	private static Point ResolveImageAnchor(Size sourceSize, Vector2 ratio)
	{
		var c = sourceSize.CenterPoint();
		return new Point(
			(int)MathF.Round(c.X + ratio.X * sourceSize.Width),
			(int)MathF.Round(c.Y + ratio.Y * sourceSize.Height));
	}

	/// <summary>
	///     Dispatches anchor resolution based on the specified <see cref="AnchorType" />.
	/// </summary>
	private static Point? TryResolveAnchorPoint(AnchorOption option, IReadOnlyList<Face> faces)
	{
		return option.Type switch
		{
			AnchorType.Face => ResolveFaceAnchor(option.Ratio, faces),
			AnchorType.Eyes => ResolveEyeAnchor(option.Ratio, faces, f => f.EyesCenter),
			AnchorType.LeftEye => ResolveEyeAnchor(option.Ratio, faces, f => f.LeftEye),
			AnchorType.RightEye => ResolveEyeAnchor(option.Ratio, faces, f => f.RightEye),
			AnchorType.Nose => ResolveNoseAnchor(option.Ratio, faces),
			AnchorType.Mouth => ResolveMouthAnchor(option.Ratio, faces, f => f.MouthCenter),
			AnchorType.LeftMouth => ResolveMouthAnchor(option.Ratio, faces, f => f.LeftMouth),
			AnchorType.RightMouth => ResolveMouthAnchor(option.Ratio, faces, f => f.RightMouth),
			_ => null
		};
	}

	/// <summary>
	///     Resolves the anchor point based in the center and average size of detected faces.
	/// </summary>
	private static Point? ResolveFaceAnchor(Vector2 ratio, IReadOnlyList<Face> faces)
	{
		var origin = faces.Centroid(f => f.FaceCenter);
		if (!origin.HasValue) return null;
		var avgW = faces.Average(f => f.Rect.Width);
		var avgH = faces.Average(f => f.Rect.Height);
		return new Point(
			(int)MathF.Round(origin.Value.X + ratio.X * (float)avgW),
			(int)MathF.Round(origin.Value.Y + ratio.Y * (float)avgH));
	}

	/// <summary>
	///     Resolves the anchor point at an eye position, offset in average distances between the eyes.
	/// </summary>
	private static Point? ResolveEyeAnchor(Vector2 ratio, IReadOnlyList<Face> faces, Func<Face, Point?> select)
	{
		var origin = faces.Centroid(select);
		if (!origin.HasValue) return null;
		var dist = faces
			.Where(f => f is { RightEye: not null, LeftEye: not null })
			.Select(f => f.RightEye!.Value.Distance(f.LeftEye!.Value))
			.DefaultIfEmpty(0f).Average();
		return new Point(
			(int)MathF.Round(origin.Value.X + ratio.X * dist),
			(int)MathF.Round(origin.Value.Y + ratio.Y * dist));
	}

	/// <summary>
	///     Resolves the anchor point based on the average position of detected noses.
	/// </summary>
	private static Point? ResolveNoseAnchor(Vector2 ratio, IReadOnlyList<Face> faces)
	{
		var origin = faces.Centroid(f => f.Nose);
		if (!origin.HasValue) return null;
		var avgW = faces.Average(f => f.Rect.Width);
		var avgH = faces.Average(f => f.Rect.Height);
		return new Point(
			(int)MathF.Round(origin.Value.X + ratio.X * (float)avgW),
			(int)MathF.Round(origin.Value.Y + ratio.Y * (float)avgH));
	}

	/// <summary>
	///     Resolves the anchor point at a mouth position, offset in average mouth widths.
	/// </summary>
	private static Point? ResolveMouthAnchor(Vector2 ratio, IReadOnlyList<Face> faces, Func<Face, Point?> select)
	{
		var origin = faces.Centroid(select);
		if (!origin.HasValue) return null;
		var dist = faces
			.Where(f => f is { RightMouth: not null, LeftMouth: not null })
			.Select(f => f.RightMouth!.Value.Distance(f.LeftMouth!.Value))
			.DefaultIfEmpty(0f).Average();
		return new Point(
			(int)MathF.Round(origin.Value.X + ratio.X * dist),
			(int)MathF.Round(origin.Value.Y + ratio.Y * dist));
	}

	#endregion
}