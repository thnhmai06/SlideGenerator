/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Recipes
 * File: RecipesDbContext.cs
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
using SlideGenerator.Infrastructure.Persistence;

namespace SlideGenerator.Infrastructure.Recipes.Persistence;

/// <summary>The <c>Recipes</c> table of the shared database.</summary>
internal sealed class RecipesDbContext(DbContextOptions<RecipesDbContext> options) : DbContext(options)
{
    private const string HistoryTable = "__EFMigrationsHistory_Recipes";

    /// <summary>Gets the recipe rows.</summary>
    public DbSet<RecipeRow> Recipes => Set<RecipeRow>();

    /// <summary>Returns the options that open <paramref name="builder" />'s database.</summary>
    public static DbContextOptions<RecipesDbContext> OptionsFor(SqliteConnectionStringBuilder builder) =>
        new DbContextOptionsBuilder<RecipesDbContext>()
            .UseSqlite(builder.ConnectionString, o => o.MigrationsHistoryTable(HistoryTable)).Options;

    /// <summary>Creates a context factory over <paramref name="builder" />'s database.</summary>
    public static IDbContextFactory<RecipesDbContext> CreateFactory(SqliteConnectionStringBuilder builder) =>
        new Factory(OptionsFor(builder));

    /// <summary>Applies the module's migrations to <paramref name="builder" />'s database.</summary>
    public static void Migrate(SqliteConnectionStringBuilder builder)
    {
        using var context = new RecipesDbContext(OptionsFor(builder));
        DatabaseMigrator.Migrate(context, HistoryTable);
    }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RecipeRow>(e =>
        {
            e.ToTable("Recipes");
            e.HasKey(r => r.Id);
            e.Property(r => r.Id).ValueGeneratedOnAdd();
            e.Property(r => r.CreatedTimestamp).HasDefaultValueSql("(strftime('%Y-%m-%dT%H:%M:%fZ', 'now'))");
            e.Property(r => r.UpdatedTimestamp).HasDefaultValueSql("(strftime('%Y-%m-%dT%H:%M:%fZ', 'now'))");
        });
    }

    private sealed class Factory(DbContextOptions<RecipesDbContext> options) : IDbContextFactory<RecipesDbContext>
    {
        public RecipesDbContext CreateDbContext() => new(options);
    }

    /// <summary>Lets <c>dotnet ef</c> create the context without the application's wiring.</summary>
    internal sealed class DesignTimeFactory : IDesignTimeDbContextFactory<RecipesDbContext>
    {
        public RecipesDbContext CreateDbContext(string[] args) =>
            new(OptionsFor(new SqliteConnectionStringBuilder { DataSource = "design.db" }));
    }
}

/// <summary>One <c>Recipes</c> row; the recipe is JSON text and timestamps are UTC text.</summary>
internal sealed class RecipeRow
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Recipe { get; set; } = "";
    public string CreatedTimestamp { get; set; } = "";
    public string UpdatedTimestamp { get; set; } = "";
}
