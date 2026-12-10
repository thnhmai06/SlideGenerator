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
using NetVipsEnums = NetVips.Enums;
using NetVipsImage = NetVips.Image;

namespace SlideGenerator.Infrastructure.Images.Adapters;

/// <summary>
///     Adapter wrapping a <see cref="NetVipsImage" /> that implements <see cref="Image" />.
/// </summary>
internal sealed class VipsImage(NetVipsImage core) : Image
{
	internal NetVipsImage Native => core;

	public override ImageMetadata Metadata => new(new Size(Native.Width, Native.Height));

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
		using var bytes = core.Cast(NetVips.Enums.BandFormat.Uchar);
		return new ImagePixels(bytes.WriteToMemory(), bytes.Width, bytes.Height, bytes.Bands);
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