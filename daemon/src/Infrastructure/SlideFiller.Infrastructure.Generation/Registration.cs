/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Generation
 * File: Registration.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.DependencyInjection;
using SlideFiller.Application.Generation.Logic;
using SlideFiller.Application.Settings.Ports;
using SlideFiller.Infrastructure.Generation.Serialization;

namespace SlideFiller.Infrastructure.Generation;

/// <summary>
///     Provides extension methods to register generation services into the dependency injection container.
/// </summary>
public static class Registration
{
	/// <summary>Adds the recipe converters and the download client.</summary>
	/// <param name="services">The service collection to add services to.</param>
	/// <returns>The updated service collection.</returns>
	public static IServiceCollection AddGenerationServices(this IServiceCollection services)
	{
		// Picked up by the run state codec, so a generation's input and worksheet state are stored in the same shape
		// as a recipe.
		services.AddSingleton<JsonConverter, ProblemJsonConverter>();
		services.AddSingleton<JsonConverter, RecipeJsonConverter>();
		services.AddSingleton<JsonConverter, ReadOnlySetJsonConverterFactory>();
		services.AddSingleton<JsonConverter, RoiOptionJsonConverter>();
		services.AddSingleton<JsonConverter, RowFilterJsonConverter>();
		services.AddSingleton<JsonConverter, ImageEditInstructionJsonConverter>();
		services.AddSingleton<Action<JsonTypeInfo>>(ImageEditInstructionJsonConverter.ConfigureModel);
		// The default loggers write every address, and a download address may hold a token.
		AddClient(services, HttpClients.Download, true);
		AddClient(services, HttpClients.Probe, false);
		return services;
	}

	private static void AddClient(IServiceCollection services, string name, bool followsRedirects)
	{
		services.AddHttpClient(name)
			.RemoveAllLoggers()
			.ConfigurePrimaryHttpMessageHandler(sp =>
			{
				var proxy = sp.GetRequiredService<ISettingProvider>().Current.Network.Proxy;
				return new HttpClientHandler
				{
					UseProxy = proxy.UseProxy,
					Proxy = proxy.GetWebProxy(),
					AllowAutoRedirect = followsRedirects,
					// A link still redirecting after this many steps is treated as broken.
					MaxAutomaticRedirections = 10
				};
			});
	}
}