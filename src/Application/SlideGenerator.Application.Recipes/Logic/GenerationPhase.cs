/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Recipes
 * File: GenerationPhase.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */


namespace SlideGenerator.Application.Recipes.Logic;

/// <summary>The names of the phases a generation job goes through; what a job persists as its phase.</summary>
public static class GenerationPhase
{
	/// <summary>The job has not produced anything yet and builds its working file.</summary>
	public const string CreatingOutput = nameof(CreatingOutput);

	/// <summary>The job builds one slide per row.</summary>
	public const string Generating = nameof(Generating);

	/// <summary>The terminal stamp of a finished job.</summary>
	public const string Done = nameof(Done);
}
