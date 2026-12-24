/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Generation
 * File: WorksheetState.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Domain.Generation.Jobs;

/// <summary>The persisted progress of a worksheet: what its presentation holds.</summary>
/// <param name="Saved">Slides saved in the presentation. The presentation can have more, and then it is right.</param>
/// <param name="Total">Rows to make, as last counted.</param>
/// <param name="HasFile">Whether the presentation is the one this worksheet makes, and not an older result.</param>
/// <param name="Warned">
///     The slide of each warning, 0 for one about the whole file. A slide that is made again takes its warnings with
///     it, and one of a slide that the presentation does not have counts for nothing.
/// </param>
/// <param name="Missing">What the recipe names and the files lack, as far as the log was told.</param>
public readonly record struct WorksheetState(int Saved, int? Total, bool HasFile = false, int[]? Warned = null,
	string[]? Missing = null);
