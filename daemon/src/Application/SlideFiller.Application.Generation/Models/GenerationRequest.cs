/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: GenerationRequest.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Generation.Recipes;

namespace SlideFiller.Application.Generation.Models;

/// <summary>The presentations to make.</summary>
/// <param name="Name">The display name of the run.</param>
/// <param name="SaveFolder">The folder the presentations are saved under.</param>
/// <param name="PresentationType">The type of the presentations.</param>
/// <param name="AllowLocalPaths">Whether a cell may name a picture on this computer.</param>
/// <param name="FillNotes">Whether placeholders in the speaker notes are replaced.</param>
/// <param name="Recipe">The mappings from worksheets to template slides.</param>
public sealed record GenerationRequest(
	string Name,
	string SaveFolder,
	OutputType PresentationType,
	bool AllowLocalPaths,
	bool FillNotes,
	Recipe Recipe)
{
	/// <summary>The display name of the run.</summary>
	public string Name { get; init; } = Name ?? string.Empty;

	/// <summary>The folder the presentations are saved under, normalized when it is absolute.</summary>
	public string SaveFolder { get; init; } =
		SaveFolder is not null && Path.IsPathFullyQualified(SaveFolder) && !SaveFolder.Contains('\0')
			? Path.GetFullPath(SaveFolder)
			: SaveFolder ?? string.Empty;

	/// <summary>The mappings; every file they read has an absolute path and an accepted extension.</summary>
	public Recipe Recipe { get; init; } = Accept(Recipe);

	private static Recipe Accept(Recipe recipe)
	{
		ArgumentNullException.ThrowIfNull(recipe);
		foreach (var mapping in recipe.Mappings)
		{
			RequireFullPath(mapping.Template.Presentation.Path);
			_ = mapping.Template.Presentation.Type;
			foreach (var source in mapping.Sources)
			{
				RequireFullPath(source.Workbook.Path);
				_ = source.Workbook.Type;
			}
		}

		return recipe;
	}

	private static void RequireFullPath(string path)
	{
		ArgumentNullException.ThrowIfNull(path);
		if (!Path.IsPathFullyQualified(path)) throw new ArgumentException($"The path '{path}' is not absolute.");
	}
}

/// <summary>The types presentations are written as.</summary>
public enum OutputType : byte
{
	/// <summary>A presentation.</summary>
	Pptx,

	/// <summary>A slide show.</summary>
	Ppsx
}
