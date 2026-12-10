/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Images
 * File: IImage.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;

namespace SlideGenerator.Domain.Images;

/// <summary>
///     Represents metadata of an image, including its dimensions.
/// </summary>
/// <param name="Size">The size of the image.</param>
/// <param name="Bands">The number of bands (channels) per pixel.</param>
public readonly record struct ImageMetadata(Size Size, int Bands);

/// <summary>
///     Uncompressed 8-bit pixels of an image, row by row and interleaved per pixel (R, G, B and optionally A for
///     <see cref="ImageMetadata.Bands" /> of 3 or 4; one grey band for 1).
/// </summary>
public readonly record struct ImagePixels(ReadOnlyMemory<byte> Data, ImageMetadata Metadata)
{
	/// <summary>
	///     Gets the pixels as an array for native callers that accept nothing else: the backing array itself when
	///     <see cref="Data" /> covers all of it, otherwise a copy.
	/// </summary>
	public byte[] ToArray()
	{
		return System.Runtime.InteropServices.MemoryMarshal.TryGetArray(Data, out var segment)
		       && segment.Offset == 0 && segment.Count == segment.Array!.Length
			? segment.Array
			: Data.ToArray();
	}
}

/// <summary>
///     Represents an abstract image that can be manipulated and queried.
/// </summary>
/// <remarks>
///     This interface decouples the core logic from specific image processing libraries like Magick.NET.
/// </remarks>
public abstract class Image : IDisposable, ICloneable
{
	public abstract ImageMetadata Metadata { get; }

	/// <summary>
	///     Returns a new image cropped to the specified region. The original image is not modified.
	/// </summary>
	/// <param name="region">The rectangle defining the region to keep.</param>
	/// <returns>A new <see cref="Image" /> containing the cropped result.</returns>
	public abstract Image Crop(Rectangle region);

	/// <summary>
	///     Returns a new image resized to the specified dimensions. The original image is not modified.
	/// </summary>
	/// <param name="size">The target size.</param>
	/// <returns>A new <see cref="Image" /> containing the resized result.</returns>
	public abstract Image Resize(Size size);

	/// <summary>
	///     Writes the image to the specified .png file path asynchronously.
	/// </summary>
	/// <param name="path">The target file path.</param>
	/// <returns>A task representing the asynchronous write operation.</returns>
	/// <summary>Reads the pixels as 8-bit interleaved bytes, without compressing them.</summary>
	public abstract ImagePixels ToPixels();

	/// <summary>Writes the image as PNG to <paramref name="path" />.</summary>
	public abstract void ToPng(string path);

	/// <summary>
	///     Writes the image in PNG format to a stream.
	/// </summary>
	/// <param name="destination">The writable stream that receives the PNG data; it is left open.</param>
	public abstract void ToPng(Stream destination);

	public abstract void Dispose();

	public abstract object Clone();
}