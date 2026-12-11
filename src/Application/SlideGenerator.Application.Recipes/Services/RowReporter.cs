/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Recipes
 * File: RowReporter.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Recipes.Messages;
using SlideGenerator.Application.Recipes.Ports;
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Domain.Recipes;
using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Application.Recipes.Services;

/// <summary>Publishes the rows of one job as <see cref="RowProgressed" /> events.</summary>
internal sealed class RowReporter(WorkflowId workflow, int job, IEventPublisher events) : IRowReporter
{
	/// <inheritdoc />
	public void Report(int row, RowStatus status, RowStage stage = RowStage.None, string? note = null)
	{
		events.Publish(new RowProgressed(workflow, job, row, status, stage, note));
	}
}
