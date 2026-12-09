/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Generator
 * File: RowStatus.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Generation;
using SlideGenerator.Domain.Generation.Requests;
namespace SlideGenerator.Application.Generation.Progress;

/// <summary>Identifies the processing status of a single data row.</summary>
public enum RowStatus
{
    Waiting,
    Processing,
    Done,
    Error
}