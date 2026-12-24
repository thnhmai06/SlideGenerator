/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows
 * File: 20261223171457_Queue.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SlideFiller.Infrastructure.Workflows.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261223171457_Queue : Migration
{
	// Runs stored in the earlier shape are dropped with their tables.
	/// <inheritdoc />
	protected override void Up(MigrationBuilder migrationBuilder)
	{
		migrationBuilder.DropTable("Jobs");
		migrationBuilder.DropTable("Workflows");

		migrationBuilder.CreateTable(
			"Workflows",
			table => new
			{
				Id = table.Column<string>("TEXT", nullable: false),
				Kind = table.Column<string>("TEXT", nullable: false),
				Name = table.Column<string>("TEXT", nullable: false),
				Input = table.Column<string>("TEXT", nullable: false),
				Order = table.Column<long>("INTEGER", nullable: true),
				Attempt = table.Column<int>("INTEGER", nullable: false),
				Created = table.Column<string>("TEXT", nullable: false),
				Finished = table.Column<string>("TEXT", nullable: true)
			},
			constraints: table => { table.PrimaryKey("PK_Workflows", x => x.Id); });

		migrationBuilder.CreateTable(
			"Jobs",
			table => new
			{
				WorkflowId = table.Column<string>("TEXT", nullable: false),
				Id = table.Column<string>("TEXT", nullable: false),
				Kind = table.Column<string>("TEXT", nullable: false),
				Status = table.Column<string>("TEXT", nullable: false),
				Order = table.Column<long>("INTEGER", nullable: false),
				Attempt = table.Column<int>("INTEGER", nullable: false),
				Warnings = table.Column<int>("INTEGER", nullable: false),
				Finished = table.Column<string>("TEXT", nullable: true),
				Error = table.Column<string>("TEXT", nullable: true),
				State = table.Column<string>("TEXT", nullable: false),
				Updated = table.Column<string>("TEXT", nullable: false)
			},
			constraints: table => { table.PrimaryKey("PK_Jobs", x => new { x.WorkflowId, x.Id }); });
	}

	/// <inheritdoc />
	protected override void Down(MigrationBuilder migrationBuilder)
	{
		migrationBuilder.DropTable("Jobs");
		migrationBuilder.DropTable("Workflows");

		migrationBuilder.CreateTable(
			"Workflows",
			table => new
			{
				Id = table.Column<string>("TEXT", nullable: false),
				Kind = table.Column<string>("TEXT", nullable: false),
				Name = table.Column<string>("TEXT", nullable: false),
				Input = table.Column<string>("TEXT", nullable: false),
				Status = table.Column<string>("TEXT", nullable: false),
				Created = table.Column<string>("TEXT", nullable: false),
				Finished = table.Column<string>("TEXT", nullable: true)
			},
			constraints: table => { table.PrimaryKey("PK_Workflows", x => x.Id); });

		migrationBuilder.CreateTable(
			"Jobs",
			table => new
			{
				WorkflowId = table.Column<string>("TEXT", nullable: false),
				Index = table.Column<int>("INTEGER", nullable: false),
				Kind = table.Column<string>("TEXT", nullable: false),
				Status = table.Column<string>("TEXT", nullable: false),
				State = table.Column<string>("TEXT", nullable: false),
				Updated = table.Column<string>("TEXT", nullable: false)
			},
			constraints: table => { table.PrimaryKey("PK_Jobs", x => new { x.WorkflowId, x.Index }); });
	}
}
