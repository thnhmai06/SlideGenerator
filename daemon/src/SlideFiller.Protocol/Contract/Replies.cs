/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Protocol
 * File: Replies.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Updates;
using SlideFiller.Domain.Workflows.Control;

namespace SlideFiller.Protocol.Contract;

#region Runs

/// <summary>Every run as of <paramref name="Revision" />.</summary>
public sealed record WorkflowList(long Revision, IReadOnlyList<Workflow> Workflows);

/// <summary>What became of a command for one run.</summary>
public sealed record WorkflowOutcome(string Workflow, Outcome Outcome);

/// <summary>What became of a command for one file.</summary>
public sealed record JobOutcome(string Workflow, string Workbook, string Job, Outcome Outcome);

/// <summary>The run that was started.</summary>
public sealed record RunStarted(string Workflow);

#endregion

#region Documents

/// <summary>The picture of one slide, or why it cannot be drawn.</summary>
public sealed record SlidePreview(int Slide, string? Path, Problem? Error);

#endregion

#region Settings

/// <summary>Every setting.</summary>
public sealed record Settings(
	PerformanceSettings Performance,
	NetworkSettings Network,
	PreviewSettings Preview,
	UpdateSettings Update);

/// <summary>How much runs at once.</summary>
public sealed record PerformanceSettings(uint MaxConcurrentJobs);

/// <summary>How pictures are downloaded.</summary>
/// <param name="MaxBytesPerSecond">0 for no limit.</param>
public sealed record NetworkSettings(
	ProxySettings Proxy,
	RetrySettings Retry,
	uint MaxDownloadBytes,
	uint MaxBytesPerSecond);

/// <summary>The proxy.</summary>
public sealed record ProxySettings(
	bool UseProxy,
	string ProxyAddress,
	string Domain,
	string Username,
	string Password);

/// <summary>How a failed download is tried again; times in seconds.</summary>
public sealed record RetrySettings(int MaxRetries, int Timeout, int MaxRetryDelay);

/// <summary>How slide previews are drawn.</summary>
public sealed record PreviewSettings(string FallbackFont);

/// <summary>How the app updates itself.</summary>
public sealed record UpdateSettings(bool AutoUpdate);

/// <summary>The settings as of <paramref name="Revision" />.</summary>
public sealed record SettingsSnapshot(long Revision, Settings Settings);

#endregion

#region Updates and daemon

/// <summary>Where the update of the app stands.</summary>
public sealed record UpdateState(
	UpdateStatus Status,
	DateTimeOffset? LastChecked,
	Release? Release,
	long Downloaded,
	Problem? Error);

/// <summary>The update state as of <paramref name="Revision" />.</summary>
public sealed record UpdateSnapshot(long Revision, UpdateState Update);

/// <summary>What the daemon is and where it keeps things.</summary>
/// <param name="LogPath">The log of this run of the daemon.</param>
public sealed record DaemonInfo(string Version, DateTimeOffset ReleasedAt, string LogPath, DaemonFolders Folders);

/// <summary>The folders of the daemon.</summary>
public sealed record DaemonFolders(string Data, string App, string Logs);

#endregion
