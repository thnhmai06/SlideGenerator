/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Logging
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
using Serilog;
using SlideGenerator.Application.Logging.Ports;
using SlideGenerator.Infrastructure.Logging.Services;

namespace SlideGenerator.Infrastructure.Logging;

/// <summary>
///     Registers the Logging module's infrastructure services.
/// </summary>
public static class Registration
{
	extension(IServiceCollection services)
	{
		/// <summary>
		///     Adds the file logger factory and the workflow log reader.
		///     The container must provide a Transient <see cref="LoggerConfiguration" />; each log file is built from its own
		///     instance.
		/// </summary>
		/// <returns>The updated service collection.</returns>
		public IServiceCollection AddLoggingServices()
		{
			services.AddLogging(builder =>
			{
				builder.ClearProviders();
				builder.AddSerilog(dispose: false);
			});
			// Singleton is safe: every CreateFile call resolves a fresh (Transient) LoggerConfiguration from the container.
			services.AddSingleton<IFileLoggerFactory>(sp =>
				new SerilogFileLoggerFactory(() => sp.GetRequiredService<LoggerConfiguration>()));
			services.AddSingleton<ILogFileReader, LogFileReader>();
			return services;
		}
	}
}
