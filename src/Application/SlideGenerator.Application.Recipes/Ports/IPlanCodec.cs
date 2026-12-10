/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Recipes
 * File: IPlanCodec.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */


using SlideGenerator.Application.Recipes.Models;
using SlideGenerator.Domain.Recipes;

namespace SlideGenerator.Application.Recipes.Ports;

/// <summary>
///     Turns what a workflow stores about itself and its jobs into text and back. The workflow layer persists the text
///     without reading it.
/// </summary>
public interface IPlanCodec
{
	/// <summary>Serializes the plan of one output file.</summary>
	string Write(OutputPlan plan);

	/// <summary>Reads back a plan written by <see cref="Write(OutputPlan)" />.</summary>
	OutputPlan Read(string text);

	/// <summary>Serializes the request a workflow was created from.</summary>
	string Write(Request request);

	/// <summary>Reads back a request written by <see cref="Write(Request)" />.</summary>
	Request ReadRequest(string text);
}

/// <summary>A sink for the live progress of single rows; never persisted.</summary>
public interface IRowEvents
{
	/// <summary>Publishes the progress of one row. Safe to call from any thread.</summary>
	void Publish(RowProgress progress);
}
