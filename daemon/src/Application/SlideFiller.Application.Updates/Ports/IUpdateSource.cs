/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Updates
 * File: IUpdateSource.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Updates;

namespace SlideFiller.Application.Updates.Ports;

/// <summary>Where the releases of the app come from.</summary>
public interface IUpdateSource
{
	/// <summary>Whether this copy of the app was packaged, so it can be updated.</summary>
	bool IsPackaged { get; }

	/// <summary>The release already downloaded and waiting for the next opening of the app, if any.</summary>
	Release? Waiting { get; }

	/// <summary>Looks for a release newer than this copy.</summary>
	/// <param name="cancellationToken">Stops waiting for the answer.</param>
	/// <returns>The release, or <see langword="null" /> when there is none.</returns>
	Task<Release?> CheckAsync(CancellationToken cancellationToken);

	/// <summary>Downloads the release that the last check found.</summary>
	/// <param name="progress">Receives the percentage downloaded.</param>
	/// <param name="cancellationToken">Stops the download.</param>
	Task DownloadAsync(Action<int> progress, CancellationToken cancellationToken);
}
