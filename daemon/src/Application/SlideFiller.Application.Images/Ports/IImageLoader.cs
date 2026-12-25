/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Images
 * File: IImageLoader.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Images;

namespace SlideFiller.Application.Images.Ports;

/// <summary>
///     Defines a factory for creating <see cref="Image" /> instances.
/// </summary>
public interface IImageLoader
{
	/// <summary>
	///     Loads an <see cref="Image" /> from the specified file path.
	/// </summary>
	/// <param name="path">The file path to the image.</param>
	/// <returns>A new <see cref="Image" /> instance.</returns>
	Image Open(string path);

	/// <summary>
	///     Retrieves metadata about an image, such as its dimensions, from the specified file path.
	/// </summary>
	/// <param name="path">The file path to the image.</param>
	/// <returns>An <see cref="SlideFiller.Domain.Images.ImageMetadata" /> instance containing metadata about the image.</returns>
	ImageMetadata GetMetadata(string path);

	/// <summary>
	///     Attempts to retrieve metadata about an image from the specified file path.
	/// </summary>
	/// <param name="path">The file path to the image.</param>
	/// <param name="metadata">
	///     When this method returns, contains an <see cref="SlideFiller.Domain.Images.ImageMetadata" /> instance containing
	///     metadata about the image,
	///     if the operation was successful; otherwise, <c>null</c>.
	/// </param>
	/// <returns>
	///     <c>true</c> if the metadata was successfully retrieved; otherwise, <c>false</c>.
	/// </returns>
	/// <exception cref="Exception">The image library itself does not work (<see cref="IsBroken" />).</exception>
	bool TryGetMetadata(string path, out ImageMetadata metadata);

	/// <summary>Whether an error says that a native library cannot be loaded, so it is no fault of the picture.</summary>
	/// <param name="error">What working on a picture threw.</param>
	static bool IsBroken(Exception error)
	{
		return error is TypeInitializationException or TypeLoadException or BadImageFormatException;
	}
}