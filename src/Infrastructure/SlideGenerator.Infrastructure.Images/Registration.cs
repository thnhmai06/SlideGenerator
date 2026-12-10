/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Images
 * File: Registration.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.DependencyInjection;
using SlideGenerator.Application.Images.Ports;
using SlideGenerator.Infrastructure.Images.Adapters;
using SlideGenerator.Infrastructure.Images.Services;

namespace SlideGenerator.Infrastructure.Images;

/// <summary>
///     DI registration for the Image module.
/// </summary>
public static class Registration
{
	extension(IServiceCollection services)
	{
		/// <summary>Registers image loading, interest cropping and face detection.</summary>
		public IServiceCollection AddImageServices()
		{
			services.AddSingleton<IImageLoader, VipsImageLoader>();
			services.AddSingleton<IInterestCropper, LibvipsInterestCropper>();
			services.AddSingleton<IFaceDetector>(new YuNetPool(() => (uint)Environment.ProcessorCount));
			return services;
		}
	}
}