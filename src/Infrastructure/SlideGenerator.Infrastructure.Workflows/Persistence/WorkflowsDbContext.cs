/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Generation
 * File: GenerationDbContext.cs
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

/// <summary>The workflows' own tables (<c>Workflows</c>, <c>Jobs</c>) in the shared <c>Data.db</c>.</summary>
internal sealed class WorkflowsDbContext(DbContextOptions<WorkflowsDbContext> options) : DbContext(options)
{
	private const string HistoryTable = "__EFMigrationsHistory_Workflows";

	public DbSet<WorkflowRow> Workflows => Set<WorkflowRow>();
	public DbSet<JobRow> Jobs => Set<JobRow>();

	public static DbContextOptions<WorkflowsDbContext> OptionsFor(SqliteConnectionStringBuilder builder)
	{
		return new DbContextOptionsBuilder<WorkflowsDbContext>()
			.UseSqlite(builder.ConnectionString, o => o.MigrationsHistoryTable(HistoryTable)).Options;
	}

	public static IDbContextFactory<WorkflowsDbContext> CreateFactory(SqliteConnectionStringBuilder builder)
	{
		return new Factory(OptionsFor(builder));
	}

	/// <summary>
	///     Migrates the workflow tables. Earlier builds kept these tables in another shape (and a database made by the
	///     original script is adopted table by table), so before the first run of these migrations the old tables and
	///     their journals are dropped. Run the other modules' <c>MigrateDatabase</c> first: they may still read the old
	///     script's journal.
	/// </summary>
	public static void Migrate(SqliteConnectionStringBuilder builder)
	{
		using (var connection = new SqliteConnection(builder.ConnectionString))
		{
			connection.Open();
			using var command = connection.CreateCommand();
			command.CommandText = $"SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = '{HistoryTable}'";
			if (command.ExecuteScalar() is null)
			{
				command.CommandText = """
				                      DROP TABLE IF EXISTS Jobs;
				                      DROP TABLE IF EXISTS Workflows;
				                      DROP TABLE IF EXISTS __EFMigrationsHistory_Generation;
				                      DROP TABLE IF EXISTS SchemaVersions;
				                      """;
				command.ExecuteNonQuery();
			}
		}

		using var context = new WorkflowsDbContext(OptionsFor(builder));
		DatabaseMigrator.Migrate(context, HistoryTable);
	}

	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		modelBuilder.Entity<WorkflowRow>(e =>
		{
			e.ToTable("Workflows");
			e.HasKey(r => r.WorkflowId);
			e.Property(r => r.Status).HasDefaultValue("Pending");
		});
		modelBuilder.Entity<JobRow>(e =>
		{
			e.ToTable("Jobs");
			e.HasKey(r => new { r.WorkflowId, r.JobId });
			e.Property(r => r.CurrentIndex).HasDefaultValue(0);
		});
	}

	private sealed class Factory(DbContextOptions<WorkflowsDbContext> options) : IDbContextFactory<WorkflowsDbContext>
	{
		public WorkflowsDbContext CreateDbContext()
		{
			return new WorkflowsDbContext(options);
		}
	}

	internal sealed class DesignTimeFactory : IDesignTimeDbContextFactory<WorkflowsDbContext>
	{
		public WorkflowsDbContext CreateDbContext(string[] args)
		{
			return new WorkflowsDbContext(OptionsFor(new SqliteConnectionStringBuilder { DataSource = "design.db" }));
		}
	}
}

/// <summary>A row of <c>Workflows</c>; stored values stay plain text/number columns.</summary>
internal sealed class WorkflowRow
{
	public string WorkflowId { get; set; } = "";
	public string Name { get; set; } = "";
	public string Properties { get; set; } = "";
	public string LogPath { get; set; } = "";
	public string CreatedAt { get; set; } = "";
	public string Status { get; set; } = "Pending";
}

/// <summary>A row of <c>Jobs</c>; the payload is opaque text written by whoever defined the job.</summary>
internal sealed class JobRow
{
	public string WorkflowId { get; set; } = "";
	public int JobId { get; set; }
	public string Status { get; set; } = "";
	public string Phase { get; set; } = "";
	public int CurrentIndex { get; set; }
	public int? TotalRows { get; set; }
	public string Payload { get; set; } = "";
	public string Resource { get; set; } = "";
	public string Timestamp { get; set; } = "";
}
