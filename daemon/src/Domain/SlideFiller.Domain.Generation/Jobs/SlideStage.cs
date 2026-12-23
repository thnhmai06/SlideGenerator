/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Generation
 * File: SlideStage.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Domain.Generation.Jobs;

/// <summary>The step under way while a slide is made.</summary>
public enum SlideStage
{
	/// <summary>No step worth naming.</summary>
	None,

	/// <summary>A picture is being downloaded.</summary>
	Downloading,

	/// <summary>A picture is being cropped.</summary>
	CroppingImage,

	/// <summary>The working file is being saved.</summary>
	SavingOutput
}
