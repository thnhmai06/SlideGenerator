/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Generation
 * File: SlideJobState.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Domain.Generation.Jobs;

/// <summary>What a <see cref="SlideJob" /> saves: enough to continue from the last saved slide.</summary>
/// <param name="Phase">Where the job is in producing its output.</param>
/// <param name="CurrentRow">The number of rows whose slide is already saved in the working file.</param>
/// <param name="TotalRows">The number of rows to generate; <see langword="null" /> until the job has started.</param>
public readonly record struct SlideJobState(GenerationPhase Phase, int CurrentRow, int? TotalRows);