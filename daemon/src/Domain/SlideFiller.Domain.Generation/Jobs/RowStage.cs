/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Generation
 * File: RowStage.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Domain.Generation.Jobs;

/// <summary>The step under way while a slide is made.</summary>
public enum RowStage
{
	/// <summary>No step worth naming.</summary>
	None,

	/// <summary>A picture is being downloaded.</summary>
	Downloading,

	/// <summary>The network is gone, and the row waits for it.</summary>
	WaitingForNetwork,

	/// <summary>A picture is being cropped.</summary>
	CroppingImage,

	/// <summary>The presentation is being saved.</summary>
	SavingSlide
}
