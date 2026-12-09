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

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Data.Sqlite;
using SlideGenerator.Infrastructure.Persistence;

namespace SlideGenerator.Infrastructure.Generation.Persistence;

/// <summary>The <c>Workflows</c> and <c>Jobs</c> tables of the shared database.</summary>
internal sealed class GenerationDbContext(DbContextOptions<GenerationDbContext> options) : DbContext(options)
{
    private const string HistoryTable = "__EFMigrationsHistory_Generation";

    /// <summary>Gets the workflow rows.</summary>
    public DbSet<WorkflowRow> Workflows => Set<WorkflowRow>();

    /// <summary>Gets the job rows.</summary>
    public DbSet<JobRow> Jobs => Set<JobRow>();

    /// <summary>Returns the options that open <paramref name="builder" />'s database.</summary>
    public static DbContextOptions<GenerationDbContext> OptionsFor(SqliteConnectionStringBuilder builder) =>
        new DbContextOptionsBuilder<GenerationDbContext>()
            .UseSqlite(builder.ConnectionString, o => o.MigrationsHistoryTable(HistoryTable)).Options;

    /// <summary>Creates a context factory over <paramref name="builder" />'s database.</summary>
    public static IDbContextFactory<GenerationDbContext> CreateFactory(SqliteConnectionStringBuilder builder) =>
        new Factory(OptionsFor(builder));

    /// <summary>Applies the module's migrations to <paramref name="builder" />'s database.</summary>
    public static void Migrate(SqliteConnectionStringBuilder builder)
    {
        using var context = new GenerationDbContext(OptionsFor(builder));
        DatabaseMigrator.Migrate(context, HistoryTable);
    }

    /// <inheritdoc />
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
            e.Property(r => r.Phase).HasDefaultValue("CreatingOutput");
            e.Property(r => r.CurrentIndex).HasDefaultValue(0);
            e.Property(r => r.AllowLocalPaths).HasDefaultValue(false);
        });
    }

    private sealed class Factory(DbContextOptions<GenerationDbContext> options) : IDbContextFactory<GenerationDbContext>
    {
        public GenerationDbContext CreateDbContext() => new(options);
    }

    /// <summary>Lets <c>dotnet ef</c> create the context without the application's wiring.</summary>
    internal sealed class DesignTimeFactory : IDesignTimeDbContextFactory<GenerationDbContext>
    {
        public GenerationDbContext CreateDbContext(string[] args) =>
            new(OptionsFor(new SqliteConnectionStringBuilder { DataSource = "design.db" }));
    }
}

/// <summary>One <c>Workflows</c> row; text and number columns are stored exactly as the schema has them.</summary>
internal sealed class WorkflowRow
{
    public string WorkflowId { get; set; } = "";
    public int RecipeId { get; set; }
    public string Name { get; set; } = "";
    public string OutputType { get; set; } = "";
    public string SaveFolder { get; set; } = "";
    public bool AllowLocalPaths { get; set; }
    public string LogPath { get; set; } = "";
    public string CreatedAt { get; set; } = "";
    public string Status { get; set; } = "Pending";
}

/// <summary>One <c>Jobs</c> row; one column per specification field, nested lists as JSON text.</summary>
internal sealed class JobRow
{
    public string WorkflowId { get; set; } = "";
    public int JobId { get; set; }
    public string Status { get; set; } = "";
    public string Phase { get; set; } = "CreatingOutput";
    public int CurrentIndex { get; set; }
    public int? TotalRows { get; set; }
    public string WorkbookPath { get; set; } = "";
    public string WorksheetName { get; set; } = "";
    public string? UsedColumnsJson { get; set; }
    public string? RowFilterType { get; set; }
    public int? RowFilterStart { get; set; }
    public int? RowFilterEnd { get; set; }
    public int? RowFilterPartitionIndex { get; set; }
    public int? RowFilterPartitionCount { get; set; }
    public string TemplatePresentationPath { get; set; } = "";
    public int TemplateSlideIndex { get; set; }
    public string TextInstructionsJson { get; set; } = "";
    public string ImageInstructionsJson { get; set; } = "";
    public string OutputPath { get; set; } = "";
    public string Timestamp { get; set; } = "";
    public bool AllowLocalPaths { get; set; }
}
