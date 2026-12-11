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

using Microsoft.EntityFrameworkCore;

namespace SlideGenerator.Infrastructure.Persistence.Services;

/// <summary>
///     Applies a module's EF Core migrations to the shared <c>Data.db</c> SQLite database. Each module owns one
///     context and one migration history table, so modules migrate independently over the same file.
/// </summary>
public static class DatabaseMigrator
{
	/// <summary>Brings the database of <paramref name="context" /> up to date in write-ahead-log mode.</summary>
	/// <param name="context">The module's context; its connection string selects the database.</param>
	public static void Migrate(DbContext context)
	{
		// The one SQL statement of the code base: EF Core and Microsoft.Data.Sqlite expose no API for the journal mode,
		// a database-file setting that is a no-op inside the migration transaction.
		context.Database.ExecuteSql($"PRAGMA journal_mode=WAL;");
		context.Database.Migrate();
	}
}
