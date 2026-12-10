/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: JobDefinition.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Application.Workflows.Models;

/// <summary>One job to start in a workflow.</summary>
/// <param name="Payload">What the job has to do, serialized by whoever defined it.</param>
/// <param name="Resource">What the job produces; two active jobs never share a resource.</param>
public sealed record JobDefinition(string Payload, string Resource);
