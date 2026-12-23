/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller
 * File: Composition.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Serilog.Events;
using Serilog.Exceptions;
using SlideFiller.Application.Cloud;
using SlideFiller.Application.Generation;
using SlideFiller.Application.Images;
using SlideFiller.Application.Updates;
using SlideFiller.Application.Workflows;
using SlideFiller.Infrastructure.Cloud;
using SlideFiller.Infrastructure.Documents;
using SlideFiller.Infrastructure.Generation;
using SlideFiller.Infrastructure.Images;
using SlideFiller.Infrastructure.Logging;
using SlideFiller.Infrastructure.Logging.Adapters;
using SlideFiller.Infrastructure.Settings;
using SlideFiller.Infrastructure.Storage;
using SlideFiller.Infrastructure.Updates;
using SlideFiller.Infrastructure.Workflows;
using SlideFiller.Protocol;
using SlideFiller.Server;

namespace SlideFiller;

/// <summary>Wires every module's Application and Infrastructure services into the container.</summary>
internal static class Composition
{
	/// <summary>Registers every module, the workflow runtime and the daemon.</summary>
	/// <param name="services">The services to add to.</param>
	/// <param name="configuration">The bootstrap configuration the log levels come from.</param>
	/// <param name="options">The daemon's listening options; the current user's pipe by default.</param>
	/// <param name="log">The daemon's own log of this run.</param>
	public static void Compose(IServiceCollection services, IConfiguration configuration, DaemonOptions? options = null,
		DaemonLog? log = null)
	{
		services.AddSingleton(configuration);
		Log.Information("Registering Infrastructure services...");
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
		services.AddSingleton<ContentWriter>(WriteContent);
		services.AddStorageServices();
		services.AddSettingsServices();
		services.AddCloudServices();
		services.AddDocumentServices();
		services.AddImageServices();
		services.AddGenerationServices();
		services.AddWorkflowServices();
		services.AddUpdateServices();

		Log.Information("Registering Application services...");
		services.AddCloudApplication();
		services.AddGenerationApplication();
		services.AddImageApplication();
		services.AddWorkflowRuntime();
		services.AddUpdateApplication();

		Log.Information("Registering Daemon services...");
		services.AddDaemon(options, log);
	}

	private static void WriteContent(Utf8JsonWriter writer, object content)
	{
		var type = content.GetType();
		writer.WriteStartObject();
		writer.WriteString("type", type.Name);
		foreach (var property in JsonSerializer.SerializeToElement(content, type, ProtocolJson.Options)
			         .EnumerateObject())
			property.WriteTo(writer);
		writer.WriteEndObject();
	}
}
