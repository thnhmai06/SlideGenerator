/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Workflows
 * File: WorkflowsDbContext.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */


using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using SlideGenerator.Infrastructure.Persistence.Services;

namespace SlideGenerator.Infrastructure.Workflows.Persistence;

/// <summary>The EF Core context of the <c>Workflows</c> and <c>Jobs</c> tables of the shared <c>Data.db</c>.</summary>
internal sealed class WorkflowsDbContext(DbContextOptions<WorkflowsDbContext> options) : DbContext(options)
{
	private const string HistoryTable = "__EFMigrationsHistory_Workflows";

	/// <summary>The stored workflows.</summary>
	public DbSet<WorkflowRow> Workflows => Set<WorkflowRow>();

	/// <summary>The stored jobs.</summary>
	public DbSet<JobRow> Jobs => Set<JobRow>();

	/// <summary>Builds the context options for a database.</summary>
	public static DbContextOptions<WorkflowsDbContext> OptionsFor(SqliteConnectionStringBuilder builder)
	{
		return new DbContextOptionsBuilder<WorkflowsDbContext>()
			.UseSqlite(builder.ConnectionString, o => o.MigrationsHistoryTable(HistoryTable)).Options;
	}

	/// <summary>Creates a context factory for a database.</summary>
	public static IDbContextFactory<WorkflowsDbContext> CreateFactory(SqliteConnectionStringBuilder builder)
	{
		return new Factory(OptionsFor(builder));
	}

	/// <summary>
	///     Applies the migrations. A database made by an earlier build (its <c>Workflows</c> table has a
	///     <c>WorkflowId</c> column) is dropped first: those builds were never released.
	/// </summary>
	public static void Migrate(SqliteConnectionStringBuilder builder)
	{
		using (var connection = new SqliteConnection(builder.ConnectionString))
		{
			connection.Open();
			using var command = connection.CreateCommand();
			command.CommandText = "SELECT 1 FROM pragma_table_info('Workflows') WHERE name = 'WorkflowId'";
			if (command.ExecuteScalar() is not null)
			{
				command.CommandText = $"""
				                       DROP TABLE Jobs;
				                       DROP TABLE Workflows;
				                       CREATE TABLE IF NOT EXISTS "{HistoryTable}" (MigrationId TEXT NOT NULL CONSTRAINT PK_{HistoryTable} PRIMARY KEY, ProductVersion TEXT NOT NULL);
				                       DELETE FROM "{HistoryTable}";
				                       """;
				command.ExecuteNonQuery();
			}
		}

		using var context = new WorkflowsDbContext(OptionsFor(builder));
		DatabaseMigrator.Migrate(context, HistoryTable);
	}

	/// <inheritdoc />
	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		modelBuilder.Entity<WorkflowRow>(e =>
		{
			e.ToTable("Workflows");
			e.HasKey(r => r.Id);
		});
		modelBuilder.Entity<JobRow>(e =>
		{
			e.ToTable("Jobs");
			e.HasKey(r => new { r.WorkflowId, r.Index });
		});
	}

	private sealed class Factory(DbContextOptions<WorkflowsDbContext> options) : IDbContextFactory<WorkflowsDbContext>
	{
		public WorkflowsDbContext CreateDbContext()
		{
			return new WorkflowsDbContext(options);
		}
	}

	/// <summary>Lets <c>dotnet ef</c> create the context.</summary>
	internal sealed class DesignTimeFactory : IDesignTimeDbContextFactory<WorkflowsDbContext>
	{
		/// <inheritdoc />
		public WorkflowsDbContext CreateDbContext(string[] args)
		{
			return new WorkflowsDbContext(OptionsFor(new SqliteConnectionStringBuilder { DataSource = "design.db" }));
		}
	}
}

/// <summary>A row of the <c>Workflows</c> table.</summary>
internal sealed class WorkflowRow
{
	public string Id { get; set; } = "";
	public string Kind { get; set; } = "";
	public string Name { get; set; } = "";
	public string Input { get; set; } = "";
	public string Status { get; set; } = "";
	public string Created { get; set; } = "";
	public string? Finished { get; set; }
}

/// <summary>A row of the <c>Jobs</c> table.</summary>
internal sealed class JobRow
{
	public string WorkflowId { get; set; } = "";
	public int Index { get; set; }
	public string Kind { get; set; } = "";
	public string Status { get; set; } = "";
	public string State { get; set; } = "";
	public string Updated { get; set; } = "";
}
