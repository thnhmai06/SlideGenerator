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
using SlideGenerator.Application.Generation.Jobs;
using SlideGenerator.Application.Generation.Workflows;
using SlideGenerator.Application.Settings;
using SlideGenerator.Application.Workflows;
using SlideGenerator.Domain.Generation.Workflows;

namespace SlideGenerator.Application.Generation;

/// <summary>Registers the slide-generation application services into the dependency injection container.</summary>
public static class Registration
{
    extension(IServiceCollection services)
    {
        /// <summary>
        ///     Adds the job gate, the job executor, the slide-generation workflow, the workflow engine and its controller,
        ///     and the <see cref="IService" /> facade to the service collection.
        /// </summary>
        /// <returns>The updated service collection.</returns>
        public IServiceCollection AddGenerationApplication()
        {
            services.AddSingleton(sp =>
            {
                var settings = sp.GetRequiredService<ISettingProvider>();
                return new JobGate(() => (int)settings.Current.Performance.MaxConcurrentJobs);
            });
            services.AddSingleton<ImageCacheFactory>();
            services.AddSingleton<JobExecutor>();
            services.AddSingleton<SlideGenerationWorkflow>();
            services.AddSingleton<IWorkflowObserver<string, WorkflowSnapshot>, GeneratorWorkflowObserver>();
            services.AddSingleton<IWorkflowResumeSource<string, WorkflowSnapshot>, GeneratorResumeSource>();
            services.AddWorkflowEngine<string, WorkflowSnapshot>();
            services.AddSingleton<IWorkflowController, WorkflowController>();
            services.AddSingleton<IService, Service>();
            return services;
        }
    }
}
