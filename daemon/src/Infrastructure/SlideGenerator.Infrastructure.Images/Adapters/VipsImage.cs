/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Images
 * File: VipsImage.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;
using SlideGenerator.Domain.Images;
using Image = SlideGenerator.Domain.Images.Image;
using NetVipsEnums = NetVips.Enums;
using NetVipsImage = NetVips.Image;

namespace SlideGenerator.Infrastructure.Images.Adapters;

/// <summary>
///     Adapter wrapping a <see cref="NetVipsImage" /> that implements <see cref="Domain.Images.Image" />.
/// </summary>
internal sealed class VipsImage(NetVipsImage core) : Image
{
	internal NetVipsImage Native => core;

	public override ImageMetadata Metadata => new(new Size(Native.Width, Native.Height), Native.Bands);

	public override Image Crop(Rectangle r)
	{
		return new VipsImage(core.ExtractArea(r.X, r.Y, r.Width, r.Height));
	}

	public override Image Resize(Size s)
	{
		return new VipsImage(core.ThumbnailImage(s.Width, s.Height, NetVipsEnums.Size.Force));
	}

	public override ImagePixels ToPixels()
	{
		// Only 1, 3 or 4 bands are exposed: drop the alpha of grey+alpha and any bands beyond RGBA.
		using var bytes = core.Cast(NetVipsEnums.BandFormat.Uchar);
		if (bytes.Bands is not (2 or > 4))
			return new ImagePixels(bytes.WriteToMemory<byte>(),
				new ImageMetadata(new Size(bytes.Width, bytes.Height), bytes.Bands));

		using var trimmed = bytes.ExtractBand(0, bytes.Bands == 2 ? 1 : 3);
		return new ImagePixels(trimmed.WriteToMemory<byte>(),
			new ImageMetadata(new Size(trimmed.Width, trimmed.Height), trimmed.Bands));
	}

	public override void ToPng(string path)
	{
		core.WriteToFile(path);
	}

	public override void ToPng(Stream destination)
	{
		core.WriteToStream(destination, ".png");
	}

	public override void Dispose()
	{
		core.Dispose();
	}

	public override object Clone()
	{
		return new VipsImage(core.Copy());
	}
}