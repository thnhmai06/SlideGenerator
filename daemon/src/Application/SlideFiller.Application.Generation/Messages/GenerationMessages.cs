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
public sealed record CompileGeneration(GenerationRequest Request) : IRequest<Compilation>;

/// <summary>Starts a request as a run.</summary>
/// <param name="Request">What the user asks for.</param>
public sealed record RunGeneration(GenerationRequest Request) : IRequest<string>;

/// <summary>Live progress of the row being worked on: not persisted, only published.</summary>
/// <param name="Run">The name of the run.</param>
/// <param name="Workbook">The name of the workbook in the run.</param>
/// <param name="Worksheet">The name of the worksheet in the workbook.</param>
/// <param name="Row">The number of the row in the worksheet, from 1, before the filter.</param>
/// <param name="Slide">The slide of the row, once it is made.</param>
/// <param name="Status">What happens to the row.</param>
/// <param name="Stage">The step under way, if any.</param>
public sealed record RowProgressed(
	string Run,
	string Workbook,
	string Worksheet,
	int Row,
	int? Slide,
	RowStatus Status,
	RowStage Stage) : Event;
