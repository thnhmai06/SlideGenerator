/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: GenerationInput.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Generation.Jobs;

namespace SlideFiller.Application.Generation.Models;

/// <summary>Everything a generation run needs to run and to resume, with no lookup of a recipe or a workbook.</summary>
/// <param name="Request">What the user asked for.</param>
/// <param name="Presentations">One entry per presentation file, every value already resolved.</param>
public sealed record GenerationInput(GenerationRequest Request, IReadOnlyList<PresentationPlan> Presentations);