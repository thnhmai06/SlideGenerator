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
using Image = SlideFiller.Domain.Images.Image;
using NetVipsEnums = NetVips.Enums;
using NetVipsImage = NetVips.Image;

namespace SlideFiller.Infrastructure.Images.Services;

/// <summary>
///     Implements <see cref="IInterestCropper" /> using libvips <c>thumbnail</c> on the PNG bytes of the source
///     <see cref="Domain.Images.Image" />; the result is reopened through <see cref="IImageLoader" />.
/// </summary>
internal sealed class LibvipsInterestCropper(IImageLoader loader) : IInterestCropper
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
		using var cropped = source.ThumbnailImage(targetSize.Width,
			targetSize.Height, crop: mode.ToVips(), size: NetVipsEnums.Size.Both);
		using var result = new MemoryStream(cropped.WriteToBuffer(".png"));
		return loader.Open(result);
	}
}