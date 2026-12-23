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

using SlideFiller.Domain.Generation.Rows;

namespace SlideFiller.Protocol.Contract;

#region Runs

/// <summary>A run appeared.</summary>
public sealed record WorkflowAdded(long Revision, Workflow Workflow, DateTimeOffset Timestamp);

/// <summary>A run changed.</summary>
public sealed record WorkflowChanged(long Revision, WorkflowRow Workflow, DateTimeOffset Timestamp);

/// <summary>A run is gone.</summary>
public sealed record WorkflowDeleted(long Revision, string Workflow, DateTimeOffset Timestamp);

/// <summary>The queue of runs, in its new order.</summary>
public sealed record WorkflowsReordered(long Revision, IReadOnlyList<string> Workflows, DateTimeOffset Timestamp);

/// <summary>A line was added to the log of a run.</summary>
public sealed record WorkflowLogWritten(string Workflow, LogLine Line, DateTimeOffset Timestamp);

/// <summary>A workbook of a run changed.</summary>
public sealed record WorkbookChanged(long Revision, string Workflow, WorkbookRow Workbook, DateTimeOffset Timestamp);

/// <summary>A workbook of a run is gone.</summary>
public sealed record WorkbookDeleted(long Revision, string Workflow, string Workbook, DateTimeOffset Timestamp);

/// <summary>A file changed.</summary>
public sealed record JobChanged(long Revision, string Workflow, string Workbook, Job Job, DateTimeOffset Timestamp);

/// <summary>A file is gone.</summary>
public sealed record JobDeleted(long Revision, string Workflow, string Workbook, string Job, DateTimeOffset Timestamp);

/// <summary>The queue of the files of a run, in its new order.</summary>
public sealed record JobsReordered(long Revision, string Workflow, IReadOnlyList<string> Jobs, DateTimeOffset Timestamp);

#endregion

#region Slides

/// <summary>Whether a slide is still being made.</summary>
public enum SlideStatus
{
	/// <summary>It is being made.</summary>
	Processing,

	/// <summary>It is made.</summary>
	Done
}

/// <summary>Where the slide being made stands.</summary>
public sealed record SlideProgressed(
	string Workflow,
	string Workbook,
	string Job,
	int Slide,
	SlideStatus Status,
	RowStage Stage,
	DateTimeOffset Timestamp);

#endregion

#region App

/// <summary>The settings changed.</summary>
public sealed record SettingsChanged(long Revision, Settings Settings, DateTimeOffset Timestamp);

/// <summary>The update of the app moved on.</summary>
public sealed record UpdateChanged(long Revision, UpdateState Update, DateTimeOffset Timestamp);

/// <summary>A line was added to the log of the daemon.</summary>
public sealed record DaemonLogWritten(SystemLine Line, DateTimeOffset Timestamp);

#endregion
