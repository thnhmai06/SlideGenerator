/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Recipes
 * File: Registration.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */


using Microsoft.Extensions.DependencyInjection;
using SlideGenerator.Application.Recipes.Logic;
using SlideGenerator.Application.Recipes.Services;
using SlideGenerator.Application.Settings;
using SlideGenerator.Application.Settings.Ports;
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Application.Workflows.Services;

namespace SlideGenerator.Application.Recipes;

/// <summary>Registers the recipe application services into the dependency injection container.</summary>
public static class Registration
{
	extension(IServiceCollection services)
	{
		/// <summary>Adds <see cref="TextComposer" />, which needs an <c>ITemplateEngine</c> from the infrastructure.</summary>
		/// <returns>The updated service collection.</returns>
		public IServiceCollection AddRecipeApplication()
		{
			services.AddSingleton<TextComposer>();
			services.AddSingleton(sp =>
			{
				var settings = sp.GetRequiredService<ISettingProvider>();
				return new JobGate(() => (int)settings.Current.Performance.MaxConcurrentJobs);
			});
			services.AddSingleton<ImageCacheFactory>();
			services.AddSingleton<JobExecutor>();
			services.AddSingleton<IJobRunner, RecipeJobRunner>();
			services.AddSingleton<IService, Service>();
			return services;
		}
	}
}
