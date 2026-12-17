/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Workflows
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
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Infrastructure.Storage.Services;
using SlideGenerator.Infrastructure.Workflows.Persistence;
using SlideGenerator.Infrastructure.Workflows.Services;

namespace SlideGenerator.Infrastructure.Workflows;

/// <summary>Registers the persistence of workflows and their jobs.</summary>
public static class Registration
{
	/// <summary>Applies the workflows' migrations to the shared <c>Data.db</c>.</summary>
	public static void MigrateDatabase(SqliteConnectionStringBuilder builder)
	{
		WorkflowsDbContext.Migrate(builder);
	}

	extension(IServiceCollection services)
	{
		/// <summary>Registers the workflow store and the state codec.</summary>
		public IServiceCollection AddWorkflowServices()
		{
			services.AddSingleton(new SqliteConnectionStringBuilder(NameAndPaths.DataFolder.DataFile.ConnectionString));
			services.AddSingleton(sp =>
				WorkflowsDbContext.CreateFactory(sp.GetRequiredService<SqliteConnectionStringBuilder>()));
			services.AddSingleton<IWorkflowStore, WorkflowStore>();
			services.AddSingleton<IStateCodec, StateCodec>();
			return services;
		}
	}
}