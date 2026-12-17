/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Generation
 * File: IRowReporter.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Domain.Generation.Rows;

namespace SlideGenerator.Application.Generation.Ports;

/// <summary>Lets a running slide job publish the live progress of its rows.</summary>
public interface IRowReporter
{
	/// <summary>Publishes the progress of one row.</summary>
	/// <param name="row">The 1-based row number in the source sheet.</param>
	/// <param name="status">What happens to the row.</param>
	/// <param name="stage">The sub-action in progress, if any.</param>
	/// <param name="note">A detail such as the URL being downloaded.</param>
	void Report(int row, RowStatus status, RowStage stage = RowStage.None, string? note = null);
}