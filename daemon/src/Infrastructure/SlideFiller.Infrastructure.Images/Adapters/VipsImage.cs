/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Images
 * File: VipsImage.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;
using NetVips;
using SlideFiller.Domain.Images;
using Image = SlideFiller.Domain.Images.Image;
using NetVipsEnums = NetVips.Enums;
using NetVipsImage = NetVips.Image;

namespace SlideFiller.Infrastructure.Images.Adapters;

/// <summary>
///     Adapter wrapping a <see cref="NetVipsImage" /> that implements <see cref="Domain.Images.Image" />.
/// </summary>
internal sealed class VipsImage(NetVipsImage core, bool plain = false) : Image
{
	internal NetVipsImage Native => core;

	public override ImageMetadata Metadata => new(new Size(Native.Width, Native.Height), Native.Bands);

	public override Image Crop(Rectangle r)
	{
		return new VipsImage(core.ExtractArea(r.X, r.Y, r.Width, r.Height));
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

	public override bool CanCopy()
	{
		if (!plain) return false;
		try
		{
			// The header alone does not tell that the pixels are all there.
			_ = core.Avg();
			return true;
		}
		catch (VipsException)
		{
			return false;
		}
	}

	public override void Encode(Stream destination)
	{
		if (!core.HasAlpha())
		{
			SaveJpeg(core, destination);
			return;
		}

		using var alpha = core.ExtractBand(core.Bands - 1);
		if (alpha.Min() < 255)
		{
			core.PngsaveStream(destination, keep: NetVipsEnums.ForeignKeep.None);
			return;
		}

		using var opaque = core.ExtractBand(0, core.Bands - 1);
		SaveJpeg(opaque, destination);
	}

	// Quality 92 with full chroma, so that text and sharp coloured edges stay clean.
	private static void SaveJpeg(NetVipsImage image, Stream destination)
	{
		image.JpegsaveStream(destination, q: 92, optimizeCoding: true,
			subsampleMode: NetVipsEnums.ForeignSubsample.Off, keep: NetVipsEnums.ForeignKeep.None);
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