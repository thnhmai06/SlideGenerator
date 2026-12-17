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
using Microsoft.EntityFrameworkCore;
using SlideGenerator.Infrastructure.Generation.Persistence;
using SlideGenerator.Infrastructure.Workflows.Persistence;
using Xunit;

namespace SlideGenerator.Infrastructure.Persistence.Tests.Unit;

/// <summary>Verifies that the module migrations build the shared database and can run again over it.</summary>
public sealed class DatabaseMigratorTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), $"DatabaseMigratorTests_{Guid.NewGuid():N}");

	/// <summary>Creates the temporary folder of the test databases.</summary>
	public DatabaseMigratorTests()
	{
		Directory.CreateDirectory(_dir);
	}

	/// <summary>Deletes the temporary folder.</summary>
	public void Dispose()
	{
		SqliteConnection.ClearAllPools();
		Directory.Delete(_dir, true);
	}

	/// <summary>
	///     A fresh database gets every module's tables in write-ahead-log mode, and migrating it again changes
	///     nothing.
	/// </summary>
	[Fact]
	public void Migrate_FreshDatabase_CreatesTablesInWalModeAndIsIdempotent()
	{
		var builder = new SqliteConnectionStringBuilder { DataSource = Path.Combine(_dir, "fresh.db") };

		MigrateAll(builder);
		var again = () => MigrateAll(builder);

		again.Should().NotThrow();
		using var recipes = new RecipesDbContext(RecipesDbContext.OptionsFor(builder));
		using var workflows = new WorkflowsDbContext(WorkflowsDbContext.OptionsFor(builder));
		recipes.Database.GetPendingMigrations().Should().BeEmpty();
		workflows.Database.GetPendingMigrations().Should().BeEmpty();
		recipes.Recipes.Should().BeEmpty();
		workflows.Workflows.Should().BeEmpty();
		workflows.Jobs.Should().BeEmpty();
		JournalMode(builder).Should().Be("wal");
	}

	// The journal mode has no EF Core API, so the test reads it the way DatabaseMigrator sets it.
	private static string? JournalMode(SqliteConnectionStringBuilder builder)
	{
		using var connection = new SqliteConnection(builder.ConnectionString);
		connection.Open();
		using var command = connection.CreateCommand();
		command.CommandText = "PRAGMA journal_mode";
		return command.ExecuteScalar() as string;
	}

	private static void MigrateAll(SqliteConnectionStringBuilder builder)
	{
		RecipesDbContext.Migrate(builder);
		WorkflowsDbContext.Migrate(builder);
	}
}