/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows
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
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Infrastructure.Storage.Services;
using SlideFiller.Infrastructure.Workflows.Persistence;
using SlideFiller.Infrastructure.Workflows.Services;

namespace SlideFiller.Infrastructure.Workflows;

/// <summary>Registers the persistence of workflows and their jobs.</summary>
public static class Registration
{
	/// <summary>
	///     Applies the workflows' migrations to the shared <c>Data.db</c>. A damaged file is set aside and a new one made.
	/// </summary>
	/// <returns>What was wrong with the file that was set aside, or <see langword="null" />.</returns>
	public static SqliteException? MigrateDatabase(SqliteConnectionStringBuilder builder)
	{
		return WorkflowsDbContext.Migrate(builder);
	}

	extension(IServiceCollection services)
	{
		/// <summary>Registers the workflow store and the state codec.</summary>
		public IServiceCollection AddWorkflowServices()
		{
			services.AddSingleton(new SqliteConnectionStringBuilder(NameAndPaths.RunsFolder.ConnectionString));
			services.AddSingleton(sp =>
				WorkflowsDbContext.CreateFactory(sp.GetRequiredService<SqliteConnectionStringBuilder>()));
			services.AddSingleton<IWorkflowStore, WorkflowStore>();
			services.AddSingleton<IStateCodec, StateCodec>();
			return services;
		}
	}
}