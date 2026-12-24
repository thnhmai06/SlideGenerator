/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Updates
 * File: UpdateState.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Shared;

namespace SlideFiller.Domain.Updates;

/// <summary>Where the update of the app stands.</summary>
public enum UpdateStatus
{
	/// <summary>Nothing has been asked, or this copy cannot be updated.</summary>
	Idle,

	/// <summary>Looking for a release.</summary>
	Checking,

	/// <summary>No newer release exists.</summary>
	UpToDate,

	/// <summary>A newer release can be downloaded.</summary>
	Available,

	/// <summary>The release is being downloaded.</summary>
	Downloading,

	/// <summary>The release is downloaded and the next opening of the app has it.</summary>
	RestartRequired,

	/// <summary>The last check or download failed.</summary>
	Failed
}

/// <summary>The state of the update of the app.</summary>
/// <param name="Status">Where it stands.</param>
/// <param name="LastChecked">When the last check ended.</param>
/// <param name="Release">The release found, if any.</param>
/// <param name="Downloaded">How many bytes of the release are downloaded.</param>
/// <param name="Error">Why the last check or download failed.</param>
public sealed record UpdateState(
	UpdateStatus Status = UpdateStatus.Idle,
	DateTimeOffset? LastChecked = null,
	Release? Release = null,
	long Downloaded = 0,
	Problem? Error = null);
