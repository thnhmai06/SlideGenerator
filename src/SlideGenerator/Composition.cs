/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator
 * File: Composition.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Serilog.Events;
using Serilog.Exceptions;
using SlideGenerator.Application.Cloud;
using SlideGenerator.Application.Generation;
using SlideGenerator.Application.Images;
using SlideGenerator.Application.Workflows;
using SlideGenerator.Host.Daemon;
using SlideGenerator.Infrastructure.Cloud;
using SlideGenerator.Infrastructure.Documents;
using SlideGenerator.Infrastructure.Generation;
using SlideGenerator.Infrastructure.Images;
using SlideGenerator.Infrastructure.Logging;
using SlideGenerator.Infrastructure.Settings;
using SlideGenerator.Infrastructure.Storage;
using SlideGenerator.Infrastructure.Workflows;

namespace SlideGenerator;

/// <summary>Wires every module's Application and Infrastructure services into the container.</summary>
internal static class Composition
{
	/// <summary>Registers every module, the workflow runtime and the daemon.</summary>
	/// <param name="services">The services to add to.</param>
	/// <param name="configuration">The bootstrap configuration the log levels come from.</param>
	/// <param name="options">The daemon's listening options; the current user's pipe by default.</param>
	public static void Compose(IServiceCollection services, IConfiguration configuration, DaemonOptions? options = null)
	{
		services.AddSingleton(configuration);
		Log.Information("Registering Foundation services...");
		services.AddTransient(sp =>
		{
			var cfg = sp.GetRequiredService<IConfiguration>();
			var level = cfg.GetValue("Logging:Workflow:MinimumLevel", LogEventLevel.Information);
			return new LoggerConfiguration()
				.MinimumLevel.Is(level)
				.Enrich.FromLogContext()
				.Enrich.WithExceptionDetails();
		});
		services.AddLoggingServices();
		services.AddStorageServices();
		services.AddSettingsServices();
		services.AddCloudServices();
		services.AddCloudApplication();

		Log.Information("Registering Domain services...");
		services.AddDocumentServices();
		services.AddGenerationApplication();
		services.AddImageServices();
		services.AddImageApplication();
		services.AddGenerationServices();

		Log.Information("Registering Application services...");
		services.AddWorkflowServices();
		services.AddWorkflowRuntime();
		services.AddDaemon(options);
	}
}