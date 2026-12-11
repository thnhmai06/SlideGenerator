/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: LoggedRun.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.Logging;
using SlideGenerator.Domain.Workflows.Jobs;

namespace SlideGenerator.Application.Workflows.Models;

/// <summary>What a running job sees of its workflow, plus the workflow's logger. The runner always passes this.</summary>
/// <param name="Logger">
///     The workflow's logger; the workflow id and the job index are already in its scope.
/// </param>
/// <param name="IsRecovery">
///     <see langword="true" /> when the job ran before in this workflow and did not complete, so it must continue
///     from its saved state.
/// </param>
/// <param name="Rows">Publishes the live progress of the job's rows.</param>
public sealed record LoggedRun(ILogger Logger, bool IsRecovery, IRowReporter Rows) : JobRun(IsRecovery, Rows);
