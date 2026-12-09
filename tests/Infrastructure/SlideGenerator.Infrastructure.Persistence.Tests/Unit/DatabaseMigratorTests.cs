/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Persistence.Tests
 * File: DatabaseMigratorTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using Microsoft.Data.Sqlite;
using SlideGenerator.Infrastructure.Generation.Persistence;
using SlideGenerator.Infrastructure.Recipes.Persistence;
using Xunit;

namespace SlideGenerator.Infrastructure.Persistence.Tests.Unit;

/// <summary>
///     Verifies that the EF Core migrations of the Generation and Recipes modules build the schema the former DbUp
///     script built, and that a database created by that script is adopted without losing its data.
/// </summary>
public sealed class DatabaseMigratorTests : IDisposable
{
    private static readonly string[] Tables = ["Recipes", "Workflows", "Jobs"];

    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"DatabaseMigratorTests_{Guid.NewGuid():N}");

    /// <summary>Creates the unique temp folder for the test's database files.</summary>
    public DatabaseMigratorTests()
    {
        Directory.CreateDirectory(_dir);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    /// <summary>A fresh database gets all three tables and write-ahead logging, and migrating again is a no-op.</summary>
    [Fact]
    public void Migrate_FreshDatabase_CreatesTablesInWalModeAndIsIdempotent()
    {
        var builder = Builder("fresh.db");

        MigrateAll(builder);
        var act = () => MigrateAll(builder);

        act.Should().NotThrow();
        Query(builder, "SELECT name FROM sqlite_master WHERE type = 'table'", r => r.GetString(0))
            .Should().Contain(Tables);
        Query(builder, "PRAGMA journal_mode", r => r.GetString(0)).Single().Should().Be("wal");
    }

    /// <summary>Every table has the same columns, types, defaults and keys as the old DbUp script produced.</summary>
    [Theory]
    [InlineData("Recipes")]
    [InlineData("Workflows")]
    [InlineData("Jobs")]
    public void Migrate_FreshDatabase_MatchesTheLegacySchema(string table)
    {
        var legacy = Builder("legacy.db");
        CreateLegacy(legacy);
        var migrated = Builder("migrated.db");
        MigrateAll(migrated);

        // SQLite may keep or drop the parentheses around a default expression; the expression itself must match.
        Columns(migrated, table).Should().Equal(Columns(legacy, table));
    }

    /// <summary>A database created by the old script keeps its rows and is adopted without re-creating tables.</summary>
    [Fact]
    public void Migrate_LegacyDatabaseWithData_KeepsDataAndRecordsTheInitialMigration()
    {
        var builder = Builder("adopt.db");
        CreateLegacy(builder);
        Execute(builder, "INSERT INTO Recipes (Name, Recipe) VALUES ('kept', '{}')");
        Execute(builder,
            "INSERT INTO Workflows (WorkflowId, RecipeId, Name, OutputType, SaveFolder, AllowLocalPaths, LogPath, CreatedAt) " +
            "VALUES ('w1', 1, 'n', 'Pptx', 'f', 0, 'l', 't')");

        var act = () => MigrateAll(builder);

        act.Should().NotThrow();
        Query(builder, "SELECT Name FROM Recipes", r => r.GetString(0)).Should().Equal("kept");
        Query(builder, "SELECT WorkflowId FROM Workflows", r => r.GetString(0)).Should().Equal("w1");
        Query(builder, "SELECT COUNT(*) FROM __EFMigrationsHistory_Generation", r => r.GetInt32(0)).Single()
            .Should().Be(1);
        Query(builder, "SELECT COUNT(*) FROM __EFMigrationsHistory_Recipes", r => r.GetInt32(0)).Single()
            .Should().Be(1);
    }

    private SqliteConnectionStringBuilder Builder(string name) =>
        new() { DataSource = Path.Combine(_dir, name) };

    private static void MigrateAll(SqliteConnectionStringBuilder builder)
    {
        GenerationDbContext.Migrate(builder);
        RecipesDbContext.Migrate(builder);
    }

    private static void CreateLegacy(SqliteConnectionStringBuilder builder)
    {
        Execute(builder, File.ReadAllText(Path.Combine("fixtures", "legacy-schema-001.sql")));
        // DbUp's journal; its presence is what marks a database as created by the old script.
        Execute(builder, "CREATE TABLE SchemaVersions (Id INTEGER PRIMARY KEY, ScriptName TEXT, Applied TEXT)");
    }

    private static List<string> Columns(SqliteConnectionStringBuilder builder, string table) =>
        Query(builder, $"SELECT name, type, \"notnull\", dflt_value, pk FROM pragma_table_info('{table}') ORDER BY cid",
            r => $"{r.GetString(0)}|{r.GetString(1)}|{(r.GetInt32(4) > 0 ? "pk" : r.GetInt32(2).ToString())}|{(r.IsDBNull(3) ? "" : r.GetString(3).Trim('(', ')'))}");

    private static void Execute(SqliteConnectionStringBuilder builder, string sql)
    {
        using var conn = new SqliteConnection(builder.ConnectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private static List<T> Query<T>(SqliteConnectionStringBuilder builder, string sql, Func<SqliteDataReader, T> read)
    {
        using var conn = new SqliteConnection(builder.ConnectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        using var reader = cmd.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read()) rows.Add(read(reader));
        return rows;
    }
}
