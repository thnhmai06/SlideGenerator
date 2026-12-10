/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Images
 * File: IImageLoader.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Images.Logic;
using SlideGenerator.Application.Images.Services;
using SlideGenerator.Domain.Images;

namespace SlideGenerator.Application.Images.Ports;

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
	/// <returns>An <see cref="SlideGenerator.Domain.Images.ImageMetadata" /> instance containing metadata about the image.</returns>
	ImageMetadata GetMetadata(string path);


	/// <summary>
	///     Attempts to retrieve metadata about an image from the specified file path.
	/// </summary>
	/// <param name="path">The file path to the image.</param>
	/// <param name="metadata">
	///     When this method returns, contains an <see cref="SlideGenerator.Domain.Images.ImageMetadata" /> instance containing metadata about the image,
	///     if the operation was successful; otherwise, <c>null</c>.
	/// </param>
	/// <returns>
	///     <c>true</c> if the metadata was successfully retrieved; otherwise, <c>false</c>.
	/// </returns>
	bool TryGetMetadata(string path, out ImageMetadata metadata);

}