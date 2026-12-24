/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: GenerationMessages.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Domain.Workflows.Workflows;

namespace SlideFiller.Application.Generation.Messages;

/// <summary>Lists the files a request would give and what is in their way, without starting it.</summary>
/// <param name="Request">What the user asks for.</param>
public sealed record CompileGeneration(GenerationRequest Request) : IRequest<IReadOnlyList<CompiledWorksheet>>;

/// <summary>Starts a request as a run.</summary>
/// <param name="Request">What the user asks for.</param>
public sealed record RunGeneration(GenerationRequest Request) : IRequest<string>;

/// <summary>Live progress of the slide being made: not persisted, only published.</summary>
/// <param name="Id">The run id.</param>
/// <param name="Workbook">The workbook id within the run.</param>
/// <param name="Worksheet">The worksheet id.</param>
/// <param name="Row">The 1-based number of the slide in the presentation.</param>
/// <param name="Status">What happens to the row.</param>
/// <param name="Stage">The step under way, if any.</param>
public sealed record RowProgressed(
	WorkflowId Id,
	Guid Workbook,
	JobId Worksheet,
	int Row,
	RowStatus Status,
	RowStage Stage) : Event;
