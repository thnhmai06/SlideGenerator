/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Workflows
 * File: WorkflowProgress.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Domain.Workflows.Workflows;

/// <summary>How far a workflow is, counted in jobs; derived from the jobs' statuses, never persisted.</summary>
/// <param name="Completed">How many jobs are complete.</param>
/// <param name="Total">How many jobs the workflow has.</param>
public readonly record struct WorkflowProgress(int Completed, int Total);
