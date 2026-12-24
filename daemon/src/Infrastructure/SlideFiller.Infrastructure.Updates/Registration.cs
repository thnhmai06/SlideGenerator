/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Updates
 * File: Registration.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.DependencyInjection;
using SlideFiller.Application.Updates.Ports;
using SlideFiller.Infrastructure.Updates.Services;

namespace SlideFiller.Infrastructure.Updates;

/// <summary>Registers the update services of the infrastructure.</summary>
public static class Registration
{
	/// <param name="services">The service collection to update.</param>
	extension(IServiceCollection services)
	{
		/// <summary>Adds the source of releases.</summary>
		/// <returns>The updated service collection.</returns>
		public IServiceCollection AddUpdateServices()
		{
			services.AddSingleton<IUpdateSource, VelopackSource>();
			return services;
		}
	}
}
