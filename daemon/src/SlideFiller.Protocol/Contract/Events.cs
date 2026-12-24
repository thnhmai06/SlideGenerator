/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Protocol
 * File: Events.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Generation.Jobs;

namespace SlideFiller.Protocol.Contract;

#region Runs

/// <summary>A run appeared.</summary>
public sealed record RunAdded(long Revision, Run Run, DateTimeOffset Timestamp);

/// <summary>A run changed.</summary>
public sealed record RunChanged(long Revision, RunInfo Run, DateTimeOffset Timestamp);

/// <summary>A run is gone.</summary>
public sealed record RunDeleted(long Revision, string Run, DateTimeOffset Timestamp);

/// <summary>The queue of runs, in its new order.</summary>
public sealed record RunsReordered(long Revision, IReadOnlyList<string> Runs, DateTimeOffset Timestamp);

/// <summary>A line was added to the log of a run.</summary>
public sealed record RunLogged(string Run, LogLine Line, DateTimeOffset Timestamp);

/// <summary>A workbook of a run changed.</summary>
public sealed record WorkbookChanged(long Revision, string Run, WorkbookInfo Workbook, DateTimeOffset Timestamp);

/// <summary>A workbook of a run is gone.</summary>
public sealed record WorkbookDeleted(long Revision, string Run, string Workbook, DateTimeOffset Timestamp);

/// <summary>A worksheet changed.</summary>
public sealed record WorksheetChanged(long Revision, string Run, string Workbook, Worksheet Worksheet, DateTimeOffset Timestamp);

/// <summary>A worksheet is gone.</summary>
public sealed record WorksheetDeleted(long Revision, string Run, string Workbook, string Worksheet, DateTimeOffset Timestamp);

/// <summary>The queue of the worksheets of a run, in its new order.</summary>
public sealed record WorksheetsReordered(long Revision, string Run, IReadOnlyList<WorksheetName> Worksheets, DateTimeOffset Timestamp);

#endregion

#region Rows

/// <summary>Where the row being made stands.</summary>
public sealed record RowProgressed(
	string Run,
	string Workbook,
	string Worksheet,
	int Row,
	int? Slide,
	RowStatus Status,
	RowStage Stage,
	DateTimeOffset Timestamp);

#endregion

#region App

/// <summary>The settings changed.</summary>
public sealed record SettingsChanged(long Revision, Settings Settings, DateTimeOffset Timestamp);

/// <summary>The update of the app moved on.</summary>
public sealed record UpdateChanged(long Revision, UpdateState Update, DateTimeOffset Timestamp);

/// <summary>A line was added to the log of the daemon.</summary>
public sealed record DaemonLogged(SystemLine Line, DateTimeOffset Timestamp);

#endregion
