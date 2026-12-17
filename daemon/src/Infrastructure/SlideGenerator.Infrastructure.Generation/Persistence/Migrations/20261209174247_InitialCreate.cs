/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Generation
 * File: 20261209174247_InitialCreate.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SlideGenerator.Infrastructure.Generation.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261209174247_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Recipes",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Recipe = table.Column<string>(type: "TEXT", nullable: false),
                CreatedTimestamp = table.Column<string>(type: "TEXT", nullable: false, defaultValueSql: "(strftime('%Y-%m-%dT%H:%M:%fZ', 'now'))"),
                UpdatedTimestamp = table.Column<string>(type: "TEXT", nullable: false, defaultValueSql: "(strftime('%Y-%m-%dT%H:%M:%fZ', 'now'))")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Recipes", x => x.Id);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Recipes");
    }
}
