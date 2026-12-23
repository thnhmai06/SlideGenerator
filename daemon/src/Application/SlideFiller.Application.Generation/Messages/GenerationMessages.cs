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
public sealed record CompileGeneration(GenerationRequest Request) : IRequest<IReadOnlyList<CompiledJob>>;

/// <summary>Starts a request as a workflow.</summary>
/// <param name="Request">What the user asks for.</param>
public sealed record RunGeneration(GenerationRequest Request) : IRequest<GenerationRun>;

/// <summary>Live progress of the slide being made: not persisted, only published.</summary>
/// <param name="Id">The workflow id.</param>
/// <param name="Workbook">The workbook id within the run.</param>
/// <param name="Job">The job id.</param>
/// <param name="Slide">The 1-based number of the slide in the file.</param>
/// <param name="Status">What happens to the slide.</param>
/// <param name="Stage">The step under way, if any.</param>
public sealed record SlideProgressed(
	WorkflowId Id,
	Guid Workbook,
	JobId Job,
	int Slide,
	SlideStatus Status,
	SlideStage Stage) : Event;
