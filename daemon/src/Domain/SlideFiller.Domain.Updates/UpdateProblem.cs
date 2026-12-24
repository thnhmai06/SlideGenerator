/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Updates
 * File: UpdateProblem.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Shared;

namespace SlideFiller.Domain.Updates;

/// <summary>Why an update of the app failed.</summary>
public abstract record UpdateProblem : Problem
{
	/// <summary>The releases could not be read.</summary>
	/// <param name="Reason">What went wrong.</param>
	public sealed record CheckFailed(string Reason) : UpdateProblem
	{
		/// <inheritdoc />
		public override string Message => $"Checking for updates failed: {Reason}";
	}

	/// <summary>The release could not be downloaded.</summary>
	/// <param name="Reason">What went wrong.</param>
	public sealed record DownloadFailed(string Reason) : UpdateProblem
	{
		/// <inheritdoc />
		public override string Message => $"Downloading the update failed: {Reason}";
	}
}
