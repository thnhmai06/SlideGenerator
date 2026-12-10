/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Shared
 * File: Registration.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.DependencyInjection;
using SlideGenerator.Application.Storage;
using SlideGenerator.Application.Storage.Ports;
using SlideGenerator.Infrastructure.Shared.Services;

namespace SlideGenerator.Infrastructure.Shared;

/// <summary>
///     Registers shared infrastructure services.
/// </summary>
public static class Registration
{
	extension(IServiceCollection services)
	{
		/// <summary>Adds the local file system behind <see cref="IFileStore" />.</summary>
		/// <returns>The updated service collection.</returns>
		public IServiceCollection AddStorageServices()
		{
			services.AddSingleton<IFileStore, LocalFileStore>();
			services.AddSingleton<IWorkspace, AppWorkspace>();
			return services;
		}
	}
}