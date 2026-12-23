/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: RowReporter.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Application.Generation.Messages;
using SlideFiller.Application.Generation.Ports;
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Domain.Generation.Rows;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Domain.Workflows.Workflows;

namespace SlideFiller.Application.Generation.Services;

/// <summary>Publishes the rows of one job as <see cref="RowProgressed" /> events.</summary>
internal sealed class RowReporter(WorkflowId workflow, JobId job, IEventPublisher events) : IRowReporter
{
	/// <inheritdoc />
	public void Report(int row, RowStatus status, RowStage stage = RowStage.None, string? note = null)
	{
		events.Publish(new RowProgressed(workflow, job, row, status, stage, note));
	}
}