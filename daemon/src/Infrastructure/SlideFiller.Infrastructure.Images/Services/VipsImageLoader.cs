/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Images
 * File: VipsImageLoader.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;
using System.Text;
using NetVips;
using SlideFiller.Application.Images.Ports;
using SlideFiller.Domain.Images;
using SlideFiller.Infrastructure.Images.Adapters;
using Image = SlideFiller.Domain.Images.Image;
using NetVipsEnums = NetVips.Enums;
using NetVipsImage = NetVips.Image;

namespace SlideFiller.Infrastructure.Images.Services;

internal sealed class VipsImageLoader : IImageLoader
{
	private const string Profile = "icc-profile-data";

	public Image Open(string path)
	{
		// Cut off pixels are an error, not grey ones.
		using var source = NetVipsImage.NewFromFile(path, failOn: NetVipsEnums.FailOn.Truncated);
		var plain = IsPlain(source);
		using var upright = source.Autorot();
		return new VipsImage(ToStandard(upright), plain);
	}

	public ImageMetadata GetMetadata(string path)
	{
		using var img = NetVipsImage.NewFromFile(path); // NetVips lazy-loading
		return new ImageMetadata(new Size(img.Width, img.Height), img.Bands);
	}

	public bool TryGetMetadata(string path, out ImageMetadata metadata)
	{
		try
		{
			metadata = GetMetadata(path);
			return true;
		}
		catch
		{
			metadata = default;
			return false;
		}
	}

	private static bool IsPlain(NetVipsImage image)
	{
		return image.Get("vips-loader") is "jpegload" or "pngload"
		       && image.Format == NetVipsEnums.BandFormat.Uchar
		       && image.Interpretation is NetVipsEnums.Interpretation.Srgb or NetVipsEnums.Interpretation.Bw
		       && (!image.Contains("orientation") || (int)image.Get("orientation") == 1)
		       && (!image.Contains(Profile) || IsSrgb((byte[])image.Get(Profile)));
	}

	// shortcut: the name of the profile is searched for, not parsed; parse the tags if a profile that only mentions
	// sRGB ever shows wrong colours.
	private static bool IsSrgb(byte[] profile)
	{
		return profile.AsSpan().IndexOf("sRGB"u8) >= 0
		       || profile.AsSpan().IndexOf(Encoding.BigEndianUnicode.GetBytes("sRGB")) >= 0;
	}

	// 8-bit sRGB, or grey without a profile. The operations are lazy: the file is decoded once, when pixels are read.
	private static NetVipsImage ToStandard(NetVipsImage image)
	{
		if (image.Contains(Profile))
			try
			{
				return image.IccTransform("srgb", embedded: true, depth: 8);
			}
			catch (VipsException)
			{
				// A broken profile: the colours are read by what the file says they are.
			}

		var grey = image.Interpretation is NetVipsEnums.Interpretation.Bw or NetVipsEnums.Interpretation.Grey16;
		return image.Colourspace(grey ? NetVipsEnums.Interpretation.Bw : NetVipsEnums.Interpretation.Srgb);
	}
}
