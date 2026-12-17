/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: Registration.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.DependencyInjection;
using SlideFiller.Application.Generation.Logic;
using SlideFiller.Application.Generation.Services;
using SlideFiller.Application.Settings.Ports;
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Application.Workflows.Services;

namespace SlideFiller.Application.Generation;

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