/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Documents
 * File: PresentationIdentifier.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Domain.Documents.Presentations;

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
        return fileExtension.ToLower() switch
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

/// <summary>
///     Uniquely identifies a PowerPoint presentation file.
/// </summary>
/// <param name="PresentationPath">The absolute or relative path to the presentation.</param>
/// <param name="PresentationPassword">Optional password if the presentation is encrypted.</param>
public readonly record struct PresentationIdentifier(string PresentationPath, string? PresentationPassword = null)
{
    /// <summary>
    ///     Gets the normalized absolute path to the presentation.
    /// </summary>
    public string PresentationPath
    {
        get;
        init => field = Path.IsPathRooted(value) ? Path.GetFullPath(value) : value;
    } = PresentationPath;

    /// <summary>
    ///     Determines the type of the presentation based on its file extension.
    /// </summary>
    /// <returns>The <see cref="PresentationType" /> corresponding to the file extension.</returns>
    public PresentationType GetPresentationType()
    {
        return PresentationTypeExtensions.FromExtension(Path.GetExtension(PresentationPath));
    }
}