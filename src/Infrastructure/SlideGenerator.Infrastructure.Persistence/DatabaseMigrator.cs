/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Persistence
 * File: DatabaseMigrator.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace SlideGenerator.Infrastructure.Persistence;

/// <summary>
///     Applies a module's EF Core migrations to the shared <c>Data.db</c> SQLite database. Each module owns one
///     context and one migration history table, so modules migrate independently over the same file.
/// </summary>
public static class DatabaseMigrator
{
    /// <summary>
    ///     Brings the database of <paramref name="context" /> up to date. A database created by the former DbUp
    ///     script (it has a <c>SchemaVersions</c> journal and no history table yet) already holds the initial schema,
    ///     so that migration is recorded as applied instead of being run again over existing tables.
    /// </summary>
    /// <param name="context">The module's context; its connection string selects the database.</param>
    /// <param name="historyTable">The module's migration history table name.</param>
    public static void Migrate(DbContext context, string historyTable)
    {
        var initial = context.Database.GetMigrations().First();
        using (var conn = new SqliteConnection(context.Database.GetConnectionString()))
        {
            conn.Open();
            // Write-ahead logging is a database-file setting and a no-op inside a migration transaction.
            Run(conn, "PRAGMA journal_mode=WAL;");
            if (Exists(conn, "SchemaVersions") && !Exists(conn, historyTable))
            {
                var version = typeof(DbContext).Assembly.GetName().Version!.ToString(3);
                Run(conn, $"CREATE TABLE \"{historyTable}\" (MigrationId TEXT NOT NULL CONSTRAINT PK_{historyTable} PRIMARY KEY, ProductVersion TEXT NOT NULL);");
                Run(conn, $"INSERT INTO \"{historyTable}\" (MigrationId, ProductVersion) VALUES ('{initial}', '{version}');");
            }
        }

        context.Database.Migrate();
    }

    private static bool Exists(SqliteConnection conn, string table)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = $name";
        cmd.Parameters.AddWithValue("$name", table);
        return cmd.ExecuteScalar() is not null;
    }

    private static void Run(SqliteConnection conn, string sql)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }
}
