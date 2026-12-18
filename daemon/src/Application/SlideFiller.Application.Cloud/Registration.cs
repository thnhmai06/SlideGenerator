/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Cloud
 * File: Registration.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SlideFiller.Application.Cloud.Ports;
using SlideFiller.Application.Cloud.Services;

namespace SlideFiller.Application.Cloud;

/// <summary>Registers the cloud application services into the dependency injection container.</summary>
public static class Registration
{
	/// <param name="services">The service collection to update.</param>
	extension(IServiceCollection services)
	{
		/// <summary>
		///     Adds <see cref="ICloudClient" />. The <see cref="CloudResolver" /> modules and the file store are provided
		///     by the infrastructure.
		/// </summary>
		/// <returns>The updated service collection.</returns>
		public IServiceCollection AddCloudApplication()
		{
			services.TryAddSingleton(TimeProvider.System);
			services.AddSingleton<BandwidthLimiter>();
			services.AddSingleton<ICloudClient, CloudClient>();
			return services;
		}
	}
}