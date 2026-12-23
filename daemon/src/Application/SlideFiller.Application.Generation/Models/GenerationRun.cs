/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: GenerationRun.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Workflows.Workflows;

namespace SlideFiller.Application.Generation.Models;

/// <summary>A run that was started.</summary>
/// <param name="Workflow">The id of its workflow.</param>
public sealed record GenerationRun(WorkflowId Workflow);
