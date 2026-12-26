/*
 * Copyright (C) 2027 Mai Thành (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Images
 * File: LibvipsInterestCropper.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideFiller.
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

		// The region is chosen on a copy that just covers the target, then taken from the original at its own size.
		var size = image.Metadata.Size;
		var cover = Math.Max((double)targetSize.Width / size.Width, (double)targetSize.Height / size.Height);
		// Never enlarged: a very flat picture would take gigabytes. The target gets smaller instead.
		var scale = Math.Min(1, cover);
		var pixels = image.ToPixels(
			new Size((int)Math.Round(size.Width * scale), (int)Math.Round(size.Height * scale)));
		using var covering = NetVipsImage.NewFromMemory(pixels.ToArray(), pixels.Metadata.Size.Width,
			pixels.Metadata.Size.Height,
			pixels.Metadata.Bands,
			NetVipsEnums.BandFormat.Uchar);
		using var chosen = covering.Smartcrop(
			Math.Clamp((int)Math.Round(targetSize.Width * scale / cover), 1, pixels.Metadata.Size.Width),
			Math.Clamp((int)Math.Round(targetSize.Height * scale / cover), 1, pixels.Metadata.Size.Height),
			interesting: mode.ToVips());

		// All keeps the whole picture.
		var window = mode == InterestType.All ? size : size.GetMaxAspectSize(targetSize);
		// An extracted area carries the negated position it was taken from.
		return image.Crop(new Rectangle(
			Math.Clamp((int)Math.Round(-chosen.Xoffset / scale), 0, size.Width - window.Width),
			Math.Clamp((int)Math.Round(-chosen.Yoffset / scale), 0, size.Height - window.Height),
			window.Width, window.Height));
	}
}