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

using System.Globalization;
using System.Reflection;
using SlideFiller.Protocol.Contract;
using SlideFiller.Infrastructure.Storage.Services;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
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
		services.AddSingleton(About(log?.Path ?? ""));
		services.AddDaemon(options, log);
	}

	private static void WriteContent(Utf8JsonWriter writer, object content)
	{
		if (WireModels.Content(content) is { } wire) JsonSerializer.Serialize(writer, wire, ProtocolJson.Options);
		else writer.WriteNullValue();
	}

	// The release workflow gives the build the date of the release; another build has the date of its own file.
	private static DaemonInfo About(string logPath)
	{
		var assembly = typeof(Composition).Assembly;
		var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
		              ?? assembly.GetName().Version?.ToString() ?? "unknown";
		var released = assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
			.FirstOrDefault(data => data.Key == "ReleaseDate")?.Value;
		return new DaemonInfo(version,
			DateTimeOffset.TryParse(released, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date)
				? date
				: File.GetLastWriteTimeUtc(Environment.ProcessPath!),
			logPath, new DaemonFolders(NameAndPaths.DataFolder.FolderPath, NameAndPaths.BasePath,
				Path.GetDirectoryName(NameAndPaths.LogsFolder.SystemPath)!));
	}
}
