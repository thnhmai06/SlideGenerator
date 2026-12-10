/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Recipes
 * File: PlanCodec.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.Json;
using SlideGenerator.Application.Recipes.Models;
using SlideGenerator.Application.Recipes.Ports;
using SlideGenerator.Domain.Recipes;
using SlideGenerator.Infrastructure.Recipes.Serialization;

namespace SlideGenerator.Infrastructure.Recipes.Services;

/// <summary>Stores plans and requests as JSON in the same format as recipes.</summary>
internal sealed class PlanCodec : IPlanCodec
{
	private static readonly JsonSerializerOptions Options = RecipePackageFormat.Data.Recipe.Format;

	/// <inheritdoc />
	public string Write(OutputPlan plan)
	{
		return JsonSerializer.Serialize(plan, Options);
	}

	/// <inheritdoc />
	public OutputPlan Read(string text)
	{
		return JsonSerializer.Deserialize<OutputPlan>(text, Options)
		       ?? throw new JsonException("The job plan is empty.");
	}

	/// <inheritdoc />
	public string Write(Request request)
	{
		return JsonSerializer.Serialize(request, Options);
	}

	/// <inheritdoc />
	public Request ReadRequest(string text)
	{
		return JsonSerializer.Deserialize<Request>(text, Options)
		       ?? throw new JsonException("The request is empty.");
	}
}
