/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Generation
 * File: Registration.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.DependencyInjection;
using SlideGenerator.Application.Generation.Logic;
using SlideGenerator.Application.Generation.Services;
using SlideGenerator.Application.Settings.Ports;
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Application.Workflows.Services;

namespace SlideGenerator.Application.Generation;

/// <summary>Registers the generation use case.</summary>
public static class Registration
{
	extension(IServiceCollection services)
	{
		/// <summary>
		///     Registers <see cref="GenerationWorkflow" />'s factory, the planner and what they need. The runtime
		///     itself comes from <c>AddWorkflowRuntime</c>.
		/// </summary>
		public IServiceCollection AddGenerationApplication()
		{
			services.AddSingleton<TextComposer>();
			services.AddSingleton(sp =>
			{
				var settings = sp.GetRequiredService<ISettingProvider>();
				return new JobGate(() => (int)settings.Current.Performance.MaxConcurrentJobs);
			});
			services.AddSingleton<ImageCacheFactory>();
			services.AddSingleton<SlideServices>();
			services.AddSingleton<GenerationWorkflowFactory>();
			services.AddSingleton<IWorkflowFactory>(sp => sp.GetRequiredService<GenerationWorkflowFactory>());
			services.AddSingleton<IGenerationPlanner, GenerationPlanner>();
			return services;
		}
	}
}