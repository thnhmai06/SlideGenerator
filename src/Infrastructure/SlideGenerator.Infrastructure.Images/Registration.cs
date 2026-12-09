/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Image
 * File: Registration.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using SlideGenerator.Application.Images.Cropping;
using SlideGenerator.Application.Images.FaceDetection;
using SlideGenerator.Application.Images.Loading;
using SlideGenerator.Domain.Images.Cropping;
using SlideGenerator.Infrastructure.Images.Cropping;
using SlideGenerator.Infrastructure.Images.FaceDetection;
using SlideGenerator.Infrastructure.Images.Loading;

namespace SlideGenerator.Infrastructure.Images;

/// <summary>
///     DI registration for the Image module.
/// </summary>
public static class Registration
{
    extension(IServiceCollection services)
    {
        /// <summary>Registers all Image module services.</summary>
        public IServiceCollection AddImageServices()
        {
            services.AddSingleton<IImageLoader, VipsImageLoader>();
            services.AddSingleton<IInterestCropper, LibvipsInterestCropper>();
            services.AddSingleton<IAnchorCropper>(sp => new AnchorCropper(
                sp.GetRequiredService<IFaceDetector>()));
            services.AddSingleton<ISmartCropper>(sp => new SmartCropper(
                sp.GetRequiredService<IAnchorCropper>(),
                sp.GetRequiredService<IInterestCropper>(),
                sp.GetService<ILogger<SmartCropper>>()));
            services.AddSingleton<IFaceDetector>(new YuNetPool(() => (uint)Environment.ProcessorCount));
            return services;
        }
    }
}