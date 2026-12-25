/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Generation
 * File: PictureProblem.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Shared;

namespace SlideFiller.Domain.Generation.Pictures;

/// <summary>Why a source gave no picture.</summary>
/// <param name="Column">The column the source came from, or <see langword="null" /> for the fallback picture.</param>
/// <param name="Source">The link or the path, as written.</param>
public abstract record PictureProblem(string? Column, string Source) : Problem
{
	/// <summary>The link or the local file cannot be reached.</summary>
	/// <param name="Column">The column the source came from, or <see langword="null" /> for the fallback picture.</param>
	/// <param name="Source">The link or the path, as written.</param>
	/// <param name="Status">The HTTP status, when the server answered.</param>
	public sealed record LinkUnreachable(string? Column, string Source, int? Status = null)
		: PictureProblem(Column, Source)
	{
		/// <inheritdoc />
		public override string Message => Status is { } status
			? $"'{Source}' cannot be reached (HTTP {status})."
			: $"'{Source}' cannot be reached.";
	}

	/// <summary>What is there is not a picture.</summary>
	/// <param name="Column">The column the source came from, or <see langword="null" /> for the fallback picture.</param>
	/// <param name="Source">The link or the path, as written.</param>
	public sealed record NotAPicture(string? Column, string Source) : PictureProblem(Column, Source)
	{
		/// <inheritdoc />
		public override string Message => $"'{Source}' is not a picture.";
	}

	/// <summary>The picture is larger than the download limit.</summary>
	/// <param name="Column">The column the source came from, or <see langword="null" /> for the fallback picture.</param>
	/// <param name="Source">The link or the path, as written.</param>
	public sealed record TooLarge(string? Column, string Source) : PictureProblem(Column, Source)
	{
		/// <inheritdoc />
		public override string Message => $"'{Source}' is larger than the download limit.";
	}

	/// <summary>A local path that is not absolute.</summary>
	/// <param name="Column">The column the source came from, or <see langword="null" /> for the fallback picture.</param>
	/// <param name="Source">The link or the path, as written.</param>
	public sealed record PathNotFull(string? Column, string Source) : PictureProblem(Column, Source)
	{
		/// <inheritdoc />
		public override string Message => $"'{Source}' is not a full path.";
	}

	/// <summary>None of the crops works on the picture.</summary>
	/// <param name="Column">The column the source came from, or <see langword="null" /> for the fallback picture.</param>
	/// <param name="Source">The link or the path, as written.</param>
	public sealed record CropFailed(string? Column, string Source) : PictureProblem(Column, Source)
	{
		/// <inheritdoc />
		public override string Message => $"No crop works on '{Source}'.";
	}

	/// <summary>The app failed while it worked on the picture, which itself may be fine.</summary>
	/// <param name="Column">The column the source came from, or <see langword="null" /> for the fallback picture.</param>
	/// <param name="Source">The link or the path, as written.</param>
	public sealed record ProcessingFailed(string? Column, string Source) : PictureProblem(Column, Source)
	{
		/// <inheritdoc />
		public override string Message => $"The app failed while it worked on '{Source}'.";
	}
}

/// <summary>The fallback picture does not exist.</summary>
/// <param name="Path">The path of the fallback picture.</param>
public sealed record FallbackNotFound(string Path) : Problem
{
	/// <inheritdoc />
	public override string Message => $"The fallback picture '{Path}' does not exist.";
}