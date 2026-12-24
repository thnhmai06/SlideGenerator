/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Documents
 * File: TemplateProblem.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Shared;

namespace SlideFiller.Domain.Documents.Presentations;

/// <summary>Why a template cannot be used.</summary>
/// <param name="Path">The file it is about.</param>
public abstract record TemplateProblem(string Path) : Problem
{
	/// <summary>The template does not exist or cannot be reached.</summary>
	/// <param name="Path">The file it is about.</param>
	public sealed record NotFound(string Path) : TemplateProblem(Path)
	{
		/// <inheritdoc />
		public override string Message => $"The template '{Path}' does not exist or cannot be reached.";
	}

	/// <summary>Another program holds the template.</summary>
	/// <param name="Path">The file it is about.</param>
	public sealed record Locked(string Path) : TemplateProblem(Path)
	{
		/// <inheritdoc />
		public override string Message => $"The template '{Path}' is open in another program.";
	}

	/// <summary>The file cannot be read as a template.</summary>
	/// <param name="Path">The file it is about.</param>
	public sealed record Corrupt(string Path) : TemplateProblem(Path)
	{
		/// <inheritdoc />
		public override string Message => $"The file '{Path}' cannot be read as a template.";
	}

	/// <summary>The template needs a password, which is not supported.</summary>
	/// <param name="Path">The file it is about.</param>
	public sealed record PasswordProtected(string Path) : TemplateProblem(Path)
	{
		/// <inheritdoc />
		public override string Message => $"The template '{Path}' is protected with a password.";
	}

	/// <summary>The template has no such slide.</summary>
	/// <param name="Path">The file it is about.</param>
	/// <param name="Slide">The slide, from 1.</param>
	public sealed record InvalidSlide(string Path, int Slide) : TemplateProblem(Path)
	{
		/// <inheritdoc />
		public override string Message => $"The template '{Path}' has no slide {Slide}.";
	}

	/// <summary>No text and no picture of the slide is to be replaced.</summary>
	/// <param name="Path">The file it is about.</param>
	/// <param name="Slide">The slide, from 1.</param>
	public sealed record NothingToReplace(string Path, int Slide) : TemplateProblem(Path)
	{
		/// <inheritdoc />
		public override string Message => $"Nothing is to be replaced on slide {Slide} of '{Path}'.";
	}

	/// <summary>The slide has no picture of a name the recipe gives.</summary>
	/// <param name="Path">The file it is about.</param>
	/// <param name="Slide">The slide, from 1.</param>
	/// <param name="Shape">The name of the shape.</param>
	public sealed record ShapeNotFound(string Path, int Slide, string Shape) : TemplateProblem(Path)
	{
		/// <inheritdoc />
		public override string Message => $"Slide {Slide} of '{Path}' has no picture '{Shape}'.";
	}

	/// <summary>The slide does not hold a placeholder the recipe fills.</summary>
	/// <param name="Path">The file it is about.</param>
	/// <param name="Slide">The slide, from 1.</param>
	/// <param name="Placeholder">The name of the placeholder.</param>
	public sealed record PlaceholderNotFound(string Path, int Slide, string Placeholder) : TemplateProblem(Path)
	{
		/// <inheritdoc />
		public override string Message => $"Slide {Slide} of '{Path}' has no placeholder '{Placeholder}'.";
	}

	/// <summary>The template was edited during the run and does not fit the unfinished file any more.</summary>
	/// <param name="Path">The file it is about.</param>
	/// <param name="Slide">The slide, from 1.</param>
	public sealed record Changed(string Path, int Slide) : TemplateProblem(Path)
	{
		/// <inheritdoc />
		public override string Message =>
			$"Slide {Slide} of '{Path}' was edited and does not fit the unfinished file any more.";
	}
}