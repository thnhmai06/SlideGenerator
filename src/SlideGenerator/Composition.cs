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
using SlideGenerator.Application.Recipes;
using SlideGenerator.Application.Cloud;
using SlideGenerator.Application.Documents;
using SlideGenerator.Application.Imaging;
using SlideGenerator.Host.Desktop;
using SlideGenerator.Infrastructure.Cloud;
using SlideGenerator.Infrastructure.Documents;
using SlideGenerator.Infrastructure.Workflows;
using SlideGenerator.Application.Workflows;
using SlideGenerator.Infrastructure.Images;
using SlideGenerator.Infrastructure.Imaging;
using SlideGenerator.Infrastructure.Recipes;
using SlideGenerator.Infrastructure.Settings;
using SlideGenerator.Infrastructure.Logging;
using SlideGenerator.Infrastructure.Shared;

namespace SlideGenerator;

/// <summary>Wires every module's Application and Infrastructure services into the container.</summary>
internal static class Composition
{
	public static void Compose(IServiceCollection services)
	{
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
		services.AddRecipeApplication();
		services.AddImageServices();
		services.AddImagingServices();
		services.AddImagingApplication();
		services.AddRecipeServices();

		Log.Information("Registering Application services...");
		services.AddJobWorkflows();
		services.AddWorkflowServices();
		services.AddDesktopServices();
	}
}