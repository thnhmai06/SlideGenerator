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
public sealed record Run(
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
public sealed record RunInfo(
	string Name,
	Status Status,
	int? Order,
	DateTimeOffset Created,
	DateTimeOffset? Finished,
	string SaveFolder,
	string LogPath,
	int Warnings);

/// <summary>A workbook of a run with its worksheets.</summary>
public sealed record Workbook(string Name, string Path, Status Status, int Warnings, IReadOnlyList<Worksheet> Worksheets);

/// <summary>A workbook of a run without its worksheets.</summary>
public sealed record WorkbookInfo(string Name, string Path, Status Status, int Warnings);

/// <summary>A worksheet of a run.</summary>
/// <param name="Source">The name of the sheet in the workbook.</param>
/// <param name="Presentation">The path of the result.</param>
public sealed record Worksheet(
	string Name,
	string Source,
	string Presentation,
	Status Status,
	int? Order,
	int Current,
	int? Total,
	int Warnings,
	DateTimeOffset? Finished,
	Problem? Error);

#endregion

#region Addresses

/// <summary>The address of a worksheet.</summary>
public sealed record WorksheetRef(string Run, string Workbook, string Worksheet);

/// <summary>A worksheet of a run that is already named.</summary>
public sealed record WorksheetName(string Workbook, string Worksheet);

/// <summary>The level of a run that a log line belongs to.</summary>
public sealed record At(string Run, string? Workbook, string? Worksheet, int? Row);

#endregion
