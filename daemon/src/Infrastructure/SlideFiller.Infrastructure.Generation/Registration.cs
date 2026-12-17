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
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using SlideFiller.Application.Generation.Logic;
using SlideFiller.Application.Generation.Persistence;
using SlideFiller.Application.Generation.Ports;
using SlideFiller.Application.Settings.Ports;
using SlideFiller.Infrastructure.Generation.Persistence;
using SlideFiller.Infrastructure.Generation.Serialization;
using SlideFiller.Infrastructure.Generation.Services;
using SlideFiller.Infrastructure.Storage.Services;

namespace SlideFiller.Infrastructure.Generation;

/// <summary>
///     Provides extension methods to register recipe services into the dependency injection container.
/// </summary>
public static class Registration
{
	/// <summary>Applies the recipe module's migrations to the database of <paramref name="builder" />.</summary>
	/// <param name="builder">The shared database's connection string builder.</param>
	public static void MigrateDatabase(SqliteConnectionStringBuilder builder)
	{
		RecipesDbContext.Migrate(builder);
	}

	/// <summary>Adds the recipe repository and package services.</summary>
	/// <param name="services">The service collection to add services to.</param>
	/// <returns>The updated service collection.</returns>
	public static IServiceCollection AddGenerationServices(this IServiceCollection services)
	{
		services.AddSingleton(new SqliteConnectionStringBuilder(NameAndPaths.DataFolder.DataFile.ConnectionString));
		services.AddSingleton(sp =>
			RecipesDbContext.CreateFactory(sp.GetRequiredService<SqliteConnectionStringBuilder>()));
		services.AddSingleton<IRecipeRepository, SqliteRecipeRepository>();
		services.AddSingleton<IRecipePackageService, RecipePackageService>();
		// Picked up by the workflow state codec, so a generation's input and job state are stored in the same shape
		// as a recipe.
		services.AddSingleton<JsonConverter, ReadOnlySetJsonConverterFactory>();
		services.AddSingleton<JsonConverter, RoiOptionJsonConverter>();
		services.AddSingleton<JsonConverter, RowFilterJsonConverter>();
		services.AddSingleton<JsonConverter, ImageEditInstructionJsonConverter>();
		services.AddSingleton<Action<JsonTypeInfo>>(ImageEditInstructionJsonConverter.ConfigureModel);
		services.AddHttpClient(HttpClients.Download)
			.ConfigurePrimaryHttpMessageHandler(sp =>
			{
				var proxy = sp.GetRequiredService<ISettingProvider>().Current.Network.Proxy;
				return new HttpClientHandler
				{
					UseProxy = proxy.UseProxy,
					Proxy = proxy.GetWebProxy(),
					// A link still redirecting after this many steps is treated as broken.
					MaxAutomaticRedirections = 10
				};
			});
		return services;
	}
}