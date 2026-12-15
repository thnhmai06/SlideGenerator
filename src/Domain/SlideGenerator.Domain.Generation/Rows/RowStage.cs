/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Generation
 * File: RowStage.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Domain.Generation.Rows;

/// <summary>Identifies a granular sub-action reported mid-execution via <c>RowProgressed.Stage</c>.</summary>
public enum RowStage
{
	None,
	Downloading,
	CroppingImage,
	SavingOutput
}