/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Images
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
using SlideGenerator.Application.Images.Services;

namespace SlideGenerator.Application.Images;

/// <summary>Registers the image-cropping application services into the dependency injection container.</summary>
public static class Registration
{
	extension(IServiceCollection services)
	{
		/// <summary>
		///     Adds <see cref="ICropper" /> and its anchor cropper. The interest cropper and the face detector are provided by
		///     the infrastructure.
		/// </summary>
		/// <returns>The updated service collection.</returns>
		public IServiceCollection AddImageApplication()
		{
			services.AddSingleton<IAnchorCropper, AnchorCropper>();
			services.AddSingleton<ICropper, Cropper>();
			return services;
		}
	}
}
