/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Workflows
 * File: 20261210073439_InitialCreate.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SlideGenerator.Infrastructure.Workflows.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261210073439_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {

        migrationBuilder.CreateTable(
            name: "Jobs",
            columns: table => new
            {
                WorkflowId = table.Column<string>(type: "TEXT", nullable: false),
                JobId = table.Column<int>(type: "INTEGER", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                Phase = table.Column<string>(type: "TEXT", nullable: false),
                CurrentIndex = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 0),
                TotalRows = table.Column<int>(type: "INTEGER", nullable: true),
                Payload = table.Column<string>(type: "TEXT", nullable: false),
                Resource = table.Column<string>(type: "TEXT", nullable: false),
                Timestamp = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Jobs", x => new { x.WorkflowId, x.JobId });
            });

        migrationBuilder.CreateTable(
            name: "Workflows",
            columns: table => new
            {
                WorkflowId = table.Column<string>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Properties = table.Column<string>(type: "TEXT", nullable: false),
                LogPath = table.Column<string>(type: "TEXT", nullable: false),
                CreatedAt = table.Column<string>(type: "TEXT", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false, defaultValue: "Pending")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Workflows", x => x.WorkflowId);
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
