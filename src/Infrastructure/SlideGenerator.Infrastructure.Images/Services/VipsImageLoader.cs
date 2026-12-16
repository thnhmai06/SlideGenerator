/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Images
 * File: VipsImageLoader.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;
using SlideGenerator.Application.Images.Ports;
using SlideGenerator.Domain.Images;
using SlideGenerator.Infrastructure.Images.Adapters;
using NetVipsImage = NetVips.Image;

namespace SlideGenerator.Infrastructure.Images.Services;

internal sealed class VipsImageLoader : IImageLoader
{
	public Image Open(string path)
	{
		using var source = NetVipsImage.NewFromFile(path);
		return new VipsImage(source.Autorot());
	}

	public Image Open(Stream stream)
	{
		using var buffer = new MemoryStream();
		stream.CopyTo(buffer);
		using var source = NetVipsImage.NewFromBuffer(buffer.ToArray());
		return new VipsImage(source.Autorot());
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
}