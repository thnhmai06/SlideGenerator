/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Images
 * File: LibvipsInterestCropper.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;
using SlideFiller.Application.Images.Ports;
using SlideFiller.Domain.Images.Cropping;
using SlideFiller.Infrastructure.Images.Adapters;
using SlideFiller.Shared;
using Image = SlideFiller.Domain.Images.Image;
using NetVipsEnums = NetVips.Enums;
using NetVipsImage = NetVips.Image;

namespace SlideFiller.Infrastructure.Images.Services;

/// <summary>
///     Implements <see cref="IInterestCropper" /> using libvips <c>smartcrop</c>: the region is chosen on a small copy
///     and cut from the source.
/// </summary>
internal sealed class LibvipsInterestCropper : IInterestCropper
{
	/// <inheritdoc />
	public Image? Crop(Image image, Size targetSize, InterestType mode)
	{
		if (targetSize.Width <= 0 || targetSize.Height <= 0) return null;

		var pixels = image.ToPixels();
		using var source = NetVipsImage.NewFromMemory(pixels.ToArray(), pixels.Metadata.Size.Width,
			pixels.Metadata.Size.Height,
			pixels.Metadata.Bands,
			NetVipsEnums.BandFormat.Uchar);
		// The region is chosen on a copy that just covers the target, then taken from the original at its own size.
		var size = pixels.Metadata.Size;
		var scale = Math.Max((double)targetSize.Width / size.Width, (double)targetSize.Height / size.Height);
		using var covering = source.ThumbnailImage((int)Math.Round(size.Width * scale),
			height: (int)Math.Round(size.Height * scale), size: NetVipsEnums.Size.Force);
		using var chosen = covering.Smartcrop(targetSize.Width, targetSize.Height, interesting: mode.ToVips());

		// All keeps the whole picture.
		var window = mode == InterestType.All ? size : size.GetMaxAspectSize(targetSize);
		// An extracted area carries the negated position it was taken from.
		return image.Crop(new Rectangle(
			Math.Clamp((int)Math.Round(-chosen.Xoffset / scale), 0, size.Width - window.Width),
			Math.Clamp((int)Math.Round(-chosen.Yoffset / scale), 0, size.Height - window.Height),
			window.Width, window.Height));
	}
}