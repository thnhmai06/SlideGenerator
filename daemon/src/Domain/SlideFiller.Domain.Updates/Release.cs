/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Updates
 * File: Release.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Domain.Updates;

/// <summary>A version of the app that can be installed, and what it changes.</summary>
public sealed record Release
{
	/// <summary>The version number.</summary>
	public string Version { get; init; } = string.Empty;

	/// <summary>The day it was released, when the notes say it.</summary>
	public DateTimeOffset? Date { get; init; }

	/// <summary>The size of the download in bytes.</summary>
	public long Size { get; init; }

	/// <summary>New features.</summary>
	public IReadOnlyList<string> Added { get; init; } = [];

	/// <summary>Changes to existing features.</summary>
	public IReadOnlyList<string> Changed { get; init; } = [];

	/// <summary>Features to be removed.</summary>
	public IReadOnlyList<string> Deprecated { get; init; } = [];

	/// <summary>Removed features.</summary>
	public IReadOnlyList<string> Removed { get; init; } = [];

	/// <summary>Fixed bugs.</summary>
	public IReadOnlyList<string> Fixed { get; init; } = [];

	/// <summary>Fixed vulnerabilities.</summary>
	public IReadOnlyList<string> Security { get; init; } = [];
}
