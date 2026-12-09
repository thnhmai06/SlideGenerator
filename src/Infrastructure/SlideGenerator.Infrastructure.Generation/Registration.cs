/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Generation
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
using SlideGenerator.Application.Generation.Persistence;
using SlideGenerator.Application.Generation.Progress;
using SlideGenerator.Application.Settings;
using SlideGenerator.Infrastructure.Generation.Persistence;
using SlideGenerator.Infrastructure.Generation.Progress;
using SlideGenerator.Infrastructure.Shared.Paths;

using SlideGenerator.Application.Generation;

namespace SlideGenerator.Infrastructure.Generation;

/// <summary>Registers the slide-generation infrastructure services into the dependency injection container.</summary>
public static class Registration
{
    extension(IServiceCollection services)
    {
        /// <summary>
        ///     Adds the image-download HTTP client, the Workflows/Jobs repositories and the workflow log reader to the
        ///     service collection.
        /// </summary>
        /// <returns>The updated service collection.</returns>
        public IServiceCollection AddGenerationInfrastructure()
        {
            services.AddLogging();
            services.AddSingleton<IWorkspace, AppWorkspace>();
            services.AddHttpClient(HttpClients.Download)
                .ConfigurePrimaryHttpMessageHandler(sp =>
                {
                    var proxy = sp.GetRequiredService<ISettingProvider>().Current.Network.Proxy;
                    return new HttpClientHandler
                    {
                        UseProxy = proxy.UseProxy,
                        Proxy = proxy.GetWebProxy()
                    };
                });
            services.AddSingleton(new SqliteConnectionStringBuilder(NameAndPaths.DataFolder.DataFile.ConnectionString));
            services.AddSingleton<IWorkflowsRepository, WorkflowsRepository>();
            services.AddSingleton<IJobsRepository, JobsRepository>();
            services.AddSingleton<ILogFileReader, LogFileReader>();
            return services;
        }
    }
}
