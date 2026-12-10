/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Recipes
 * File: Registration.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using SlideGenerator.Application.Recipes;
using SlideGenerator.Application.Recipes.Logic;
using SlideGenerator.Application.Settings.Ports;
using SlideGenerator.Application.Recipes.Persistence;
using SlideGenerator.Application.Recipes.Ports;
using SlideGenerator.Infrastructure.Recipes.Persistence;
using SlideGenerator.Infrastructure.Recipes.Services;
using SlideGenerator.Infrastructure.Shared.Services;

namespace SlideGenerator.Infrastructure.Recipes;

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
	public static IServiceCollection AddRecipeServices(this IServiceCollection services)
	{
		services.AddSingleton(new SqliteConnectionStringBuilder(NameAndPaths.DataFolder.DataFile.ConnectionString));
		services.AddSingleton(sp =>
			RecipesDbContext.CreateFactory(sp.GetRequiredService<SqliteConnectionStringBuilder>()));
		services.AddSingleton<IRecipeRepository, SqliteRecipeRepository>();
		services.AddSingleton<IRecipePackageService, RecipePackageService>();
		services.AddSingleton<IPlanCodec, PlanCodec>();
		services.AddHttpClient(HttpClients.Download)
			.ConfigurePrimaryHttpMessageHandler(sp =>
			{
				var proxy = sp.GetRequiredService<ISettingProvider>().Current.Network.Proxy;
				return new HttpClientHandler { UseProxy = proxy.UseProxy, Proxy = proxy.GetWebProxy() };
			});
		return services;
	}
}