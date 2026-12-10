/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Documents
 * File: Presentation.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Domain.Documents.Presentations;

/// <summary>A presentation, as a reader sees it. Disposing releases the underlying document.</summary>
public abstract class ReadOnlyPresentation : IDisposable
{
	/// <summary>Gets the slides in order.</summary>
	public IEnumerable<ReadOnlySlide> Slides => ReadOnlySlides;

	/// <summary>Gets the identifier the presentation was opened with.</summary>
	public abstract PresentationIdentifier Identifier { get; }

	/// <summary>Gets the number of slides.</summary>
	public abstract int SlideCount { get; }

	/// <summary>Gets whether the document is protected against writing.</summary>
	public abstract bool IsWriteProtected { get; }

	/// <summary>Gets the slides to expose through <see cref="Slides" />.</summary>
	protected abstract IEnumerable<ReadOnlySlide> ReadOnlySlides { get; }

	/// <inheritdoc />
	public abstract void Dispose();

	/// <summary>Describes the presentation and its slides.</summary>
	public PresentationSummary Summarize()
	{
		var slides = Slides
			.Select((slide, index) => slide.Summarize() with { Slide = new SlideIdentifier(index + 1) })
			.ToList();
		return new PresentationSummary(Identifier, slides);
	}
}

/// <summary>A presentation whose slides can be added and removed.</summary>
public abstract class Presentation : ReadOnlyPresentation
{
	/// <summary>Gets the slides in order.</summary>
	public new abstract IEnumerable<Slide> Slides { get; }

	/// <inheritdoc />
	protected sealed override IEnumerable<ReadOnlySlide> ReadOnlySlides => Slides;

	/// <summary>Removes the slide at <paramref name="index" />.</summary>
	public abstract void RemoveSlideAt(int index);

	/// <summary>Appends a copy of <paramref name="slide" />.</summary>
	public abstract void AddSlide(ReadOnlySlide slide);

	/// <summary>Removes the encryption of the document.</summary>
	public abstract void RemoveEncryption();

	/// <summary>Removes the write protection of the document.</summary>
	public abstract void RemoveWriteProtection();

	/// <summary>Saves the presentation back to the file it was opened from.</summary>
	public abstract void Save();

	/// <summary>Saves the presentation to <paramref name="path" />.</summary>
	public abstract void Save(string path);

	/// <summary>Saves the presentation to <paramref name="stream" />.</summary>
	public abstract void Save(Stream stream);
}

/// <summary>
///     Uniquely identifies a PowerPoint presentation file.
/// </summary>
/// <param name="Path">The absolute or relative path to the presentation.</param>
/// <param name="Password">Optional password if the presentation is encrypted.</param>
public readonly record struct PresentationIdentifier(string Path, string? Password = null)
{
	/// <summary>
	///     Gets the normalized absolute path to the presentation.
	/// </summary>
	public string Path
	{
		get;
		init => field = System.IO.Path.IsPathRooted(value) ? System.IO.Path.GetFullPath(value) : value;
	} = Path;

	/// <summary>
	///     Gets the type of the presentation based on its file extension.
	/// </summary>
	public PresentationType Type => PresentationTypeExtensions.FromExtension(System.IO.Path.GetExtension(Path));
}

/// <summary>
///     Specifies the supported file extensions for presentations.
/// </summary>
public enum PresentationType : byte
{
	/// <summary>PowerPoint Template (.potx)</summary>
	Potx,

	/// <summary>Standard PowerPoint Presentation (.pptx)</summary>
	Pptx,

	/// <summary>PowerPoint Slideshow (.ppsx)</summary>
	Ppsx
}

/// <summary>
///     Provides extension methods and utilities for <see cref="PresentationType" />.
/// </summary>
public static class PresentationTypeExtensions
{
	/// <summary>
	///     Resolves the <see cref="PresentationType" /> from a file extension.
	/// </summary>
	/// <param name="fileExtension">The file extension (case-insensitive).</param>
	/// <returns>The corresponding <see cref="PresentationType" />.</returns>
	/// <exception cref="ArgumentException">Thrown if the extension is not supported.</exception>
	public static PresentationType FromExtension(string fileExtension)
	{
		return fileExtension.ToLowerInvariant() switch
		{
			".potx" => PresentationType.Potx,
			".pptx" => PresentationType.Pptx,
			".ppsx" => PresentationType.Ppsx,
			_ => throw new ArgumentException($"Unsupported file extension: {fileExtension}", nameof(fileExtension))
		};
	}

	/// <summary>
	///     Gets the standard file extension associated with the specified presentation type.
	/// </summary>
	/// <param name="type">The presentation type.</param>
	/// <returns>The file extension (e.g., ".pptx").</returns>
	/// <exception cref="ArgumentOutOfRangeException">Thrown if the type is not recognized.</exception>
	public static string ToExtension(this PresentationType type)
	{
		return type switch
		{
			PresentationType.Potx => ".potx",
			PresentationType.Pptx => ".pptx",
			PresentationType.Ppsx => ".ppsx",
			_ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
		};
	}
}

/// <summary>Describes a presentation and its slides.</summary>
/// <param name="Presentation">Identifies the summarized presentation.</param>
/// <param name="Slides">The summaries of the slides.</param>
public record PresentationSummary(PresentationIdentifier Presentation, IReadOnlyList<SlideSummary> Slides);