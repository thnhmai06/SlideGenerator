/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: WorkflowDetail.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Logging.Models;
using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Application.Workflows.Models;

/// <summary>A workflow snapshot together with its log.</summary>
/// <param name="Workflow">The snapshot.</param>
/// <param name="Logs">The parsed lines of the workflow's log file; empty when logs were not asked for.</param>
public sealed record WorkflowDetail(WorkflowView Workflow, IReadOnlyList<LogEntry> Logs);
