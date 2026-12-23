/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Protocol
 * File: Runs.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Workflows.Control;

namespace SlideFiller.Protocol.Contract;

#region Tree

/// <summary>A run with its whole tree.</summary>
public sealed record Workflow(
	string Id,
	string Name,
	Status Status,
	int? Order,
	DateTimeOffset Created,
	DateTimeOffset? Finished,
	string SaveFolder,
	string LogPath,
	int Warnings,
	IReadOnlyList<Workbook> Workbooks);

/// <summary>A run without its workbooks.</summary>
public sealed record WorkflowRow(
	string Id,
	string Name,
	Status Status,
	int? Order,
	DateTimeOffset Created,
	DateTimeOffset? Finished,
	string SaveFolder,
	string LogPath,
	int Warnings);

/// <summary>A workbook of a run with its files.</summary>
public sealed record Workbook(string Id, string Path, Status Status, int Warnings, IReadOnlyList<Job> Jobs);

/// <summary>A workbook of a run without its files.</summary>
public sealed record WorkbookRow(string Id, string Path, Status Status, int Warnings);

/// <summary>A file of a run.</summary>
public sealed record Job(
	string Id,
	string Worksheet,
	string Output,
	Status Status,
	int? Order,
	int Current,
	int? Total,
	int Warnings,
	DateTimeOffset? Finished,
	Problem? Error);

#endregion

#region Addresses

/// <summary>The address of a file.</summary>
public sealed record JobRef(string Workflow, string Workbook, string Job);

/// <summary>The level of a run that a log line belongs to.</summary>
public sealed record At(string Workflow, string? Workbook, string? Job, int? Slide);

#endregion
