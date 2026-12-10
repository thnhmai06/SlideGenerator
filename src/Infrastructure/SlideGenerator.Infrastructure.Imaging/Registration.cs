/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Imaging
 * File: Registration.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.DependencyInjection;
using SlideGenerator.Application.Imaging.Ports;
using SlideGenerator.Infrastructure.Imaging.Adapters;
using SlideGenerator.Infrastructure.Imaging.Services;

namespace SlideGenerator.Infrastructure.Imaging;

/// <summary>
///     Registers the Imaging module's infrastructure services.
/// </summary>
public static class Registration
{
	extension(IServiceCollection services)
	{
		/// <summary>Registers interest cropping and face detection.</summary>
		public IServiceCollection AddImagingServices()
		{
			services.AddSingleton<IInterestCropper, LibvipsInterestCropper>();
			services.AddSingleton<IFaceDetector>(new YuNetPool(() => (uint)Environment.ProcessorCount));
			return services;
		}
	}
}
