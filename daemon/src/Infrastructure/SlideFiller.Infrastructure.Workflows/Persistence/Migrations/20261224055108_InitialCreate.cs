/*
 * Copyright (C) 2027 Mai Thành (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows
 * File: 20261224055108_InitialCreate.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideFiller.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SlideFiller.Infrastructure.Workflows.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261224055108_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Jobs",
            columns: table => new
            {
                Workflow = table.Column<string>(type: "TEXT", nullable: false),
                Key = table.Column<string>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Kind = table.Column<string>(type: "TEXT", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                Order = table.Column<long>(type: "INTEGER", nullable: false),
                Attempt = table.Column<int>(type: "INTEGER", nullable: false),
                Warnings = table.Column<int>(type: "INTEGER", nullable: false),
                Finished = table.Column<string>(type: "TEXT", nullable: true),
                Error = table.Column<string>(type: "TEXT", nullable: true),
                State = table.Column<string>(type: "TEXT", nullable: false),
                Updated = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Jobs", x => new { x.Workflow, x.Key });
            });

        migrationBuilder.CreateTable(
            name: "Workflows",
            columns: table => new
            {
                Key = table.Column<string>(type: "TEXT", nullable: false),
                Kind = table.Column<string>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Input = table.Column<string>(type: "TEXT", nullable: false),
                Order = table.Column<long>(type: "INTEGER", nullable: true),
                Attempt = table.Column<int>(type: "INTEGER", nullable: false),
                Created = table.Column<string>(type: "TEXT", nullable: false),
                Finished = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Workflows", x => x.Key);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Jobs");

        migrationBuilder.DropTable(
            name: "Workflows");
    }
}
