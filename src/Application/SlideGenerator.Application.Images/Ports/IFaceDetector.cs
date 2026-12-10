/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Images
 * File: IFaceDetector.cs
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
using SlideGenerator.Domain.Images.Faces;

namespace SlideGenerator.Application.Images.Ports;

/// <summary>
///     Defines a mechanism for detecting faces within image data.
/// </summary>
public interface IFaceDetector : IDisposable
{
	/// <summary>
	///     Detects faces in the specified image.
	/// </summary>
	public Task<IReadOnlyList<DetectedFace>> DetectAsync(Image image);
}