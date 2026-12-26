/*
 * Copyright (C) 2027 Mai Thành (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Images
 * File: VipsImage.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideFiller.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;
using SlideFiller.Domain.Images;
using Image = SlideFiller.Domain.Images.Image;
using NetVipsEnums = NetVips.Enums;
using NetVipsImage = NetVips.Image;

namespace SlideFiller.Infrastructure.Images.Adapters;

/// <summary>
///     Adapter wrapping a <see cref="NetVipsImage" /> that implements <see cref="Domain.Images.Image" />.
/// </summary>
internal sealed class VipsImage(NetVipsImage core) : Image
{
	private const int PngCompression = 3;

	internal NetVipsImage Native => core;

	public override ImageMetadata Metadata => new(new Size(Native.Width, Native.Height), Native.Bands);

	public override Image Crop(Rectangle r)
	{
		return new VipsImage(core.ExtractArea(r.X, r.Y, r.Width, r.Height));
	}

	public override ImagePixels ToPixels(Size size)
	{
		// Scaled while the pixels are read, so they are never held a second time at full size.
		using var scaled = size == Metadata.Size
			? core.Copy()
			: core.ThumbnailImage(size.Width, size.Height, NetVipsEnums.Size.Force);
		// Only 1, 3 or 4 bands are exposed: drop the alpha of grey+alpha and any bands beyond RGBA.
		using var bytes = scaled.Cast(NetVipsEnums.BandFormat.Uchar);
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

	public override void Encode(Stream destination)
	{
		// On photos this takes half the time of the defaults of the library and gives a much smaller file.
		core.PngsaveStream(destination, PngCompression, filter: NetVipsEnums.ForeignPngFilter.Up,
			keep: NetVipsEnums.ForeignKeep.None);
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