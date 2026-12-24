/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Generation
 * File: PresentationProblem.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Shared;

namespace SlideFiller.Domain.Generation.Jobs;

/// <summary>What is in the way of a presentation.</summary>
/// <param name="Path">The file it is about.</param>
public abstract record PresentationProblem(string Path) : Problem
{
	/// <summary>The presentation is open in another program.</summary>
	/// <param name="Path">The file it is about.</param>
	public sealed record Locked(string Path) : PresentationProblem(Path)
	{
		/// <inheritdoc />
		public override string Message => $"The file '{Path}' is open in another program.";
	}

	/// <summary>The folder cannot be created or written to.</summary>
	/// <param name="Path">The file it is about.</param>
	public sealed record FolderNotWritable(string Path) : PresentationProblem(Path)
	{
		/// <inheritdoc />
		public override string Message => $"The folder '{Path}' cannot be written to.";
	}

	/// <summary>The presentation is also an input of this run.</summary>
	/// <param name="Path">The file it is about.</param>
	public sealed record OverwritesInput(string Path) : PresentationProblem(Path)
	{
		/// <inheritdoc />
		public override string Message => $"The presentation '{Path}' is also an input of this run.";
	}

	/// <summary>A run that is not over makes the same file.</summary>
	/// <param name="Path">The file it is about.</param>
	public sealed record UsedByAnotherRun(string Path) : PresentationProblem(Path)
	{
		/// <inheritdoc />
		public override string Message => $"Another run already makes '{Path}'.";
	}

	/// <summary>A file is there and will be replaced.</summary>
	/// <param name="Path">The file it is about.</param>
	public sealed record WillOverwrite(string Path) : PresentationProblem(Path)
	{
		/// <inheritdoc />
		public override string Message => $"The file '{Path}' will be replaced.";
	}
}