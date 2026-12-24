/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows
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
using SlideFiller.Infrastructure.Persistence.Services;

namespace SlideFiller.Infrastructure.Workflows.Persistence;

/// <summary>The EF Core context of the <c>Workflows</c> and <c>Jobs</c> tables of the shared <c>Data.db</c>.</summary>
internal sealed class WorkflowsDbContext(DbContextOptions<WorkflowsDbContext> options) : DbContext(options)
{
	private const string HistoryTable = "__EFMigrationsHistory_Workflows";

	// SQLite result codes.
	private const int Corrupt = 11;
	private const int NotADatabase = 26;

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
	///     Applies the migrations and reads every row. A file that SQLite calls damaged, or no database at all, is set
	///     aside as <c>*.broken.db</c> and a new one is made; any other failure is thrown and leaves the file.
	/// </summary>
	/// <returns>What was wrong with the file that was set aside, or <see langword="null" />.</returns>
	public static SqliteException? Migrate(SqliteConnectionStringBuilder builder)
	{
		try
		{
			Open(builder);
			return null;
		}
		catch (SqliteException damage) when (damage.SqliteErrorCode is Corrupt or NotADatabase)
		{
			SqliteConnection.ClearAllPools();
			SetAside(Path.GetFullPath(builder.DataSource));
			Open(builder);
			return damage;
		}
	}

	private static void Open(SqliteConnectionStringBuilder builder)
	{
		using var context = new WorkflowsDbContext(OptionsFor(builder));
		DatabaseMigrator.Migrate(context);
		// Damage can hide in pages that only reading the rows reaches. The keys are read from their indexes.
		_ = context.Workflows.AsNoTracking().ToList();
		_ = context.Jobs.AsNoTracking().ToList();
		_ = context.Workflows.Select(row => row.Key).ToList();
		_ = context.Jobs.Select(row => new { row.Workflow, row.Key }).ToList();
	}

	private static void SetAside(string database)
	{
		var broken = Path.ChangeExtension(database, ".broken.db");
		// The journals go along: left behind, SQLite would apply them to the new database.
		foreach (var suffix in (string[])["", "-wal", "-shm", "-journal"])
		{
			File.Delete(broken + suffix);
			if (File.Exists(database + suffix)) File.Move(database + suffix, broken + suffix);
		}
	}

	/// <inheritdoc />
	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		modelBuilder.Entity<WorkflowRow>(e =>
		{
			e.ToTable("Workflows");
			e.HasKey(r => r.Key);
		});
		modelBuilder.Entity<JobRow>(e =>
		{
			e.ToTable("Jobs");
			e.HasKey(r => new { r.Workflow, r.Key });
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
	// The name as names are told apart: SQLite compares letters outside ASCII exactly.
	public string Key { get; set; } = "";
	public string Kind { get; set; } = "";
	public string Name { get; set; } = "";
	public string Input { get; set; } = "";
	public long? Order { get; set; }
	public int Attempt { get; set; }
	public string Created { get; set; } = "";
	public string? Finished { get; set; }
}

internal sealed class JobRow
{
	public string Workflow { get; set; } = "";
	public string Key { get; set; } = "";
	public string Name { get; set; } = "";
	public string Kind { get; set; } = "";
	public string Status { get; set; } = "";
	public long Order { get; set; }
	public int Attempt { get; set; }
	public int Warnings { get; set; }
	public string? Finished { get; set; }
	public string? Error { get; set; }
	public string State { get; set; } = "";
	public string Updated { get; set; } = "";
}
