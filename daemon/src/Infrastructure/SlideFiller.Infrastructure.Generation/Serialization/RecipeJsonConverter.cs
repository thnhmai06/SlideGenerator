/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Generation
 * File: RecipeJsonConverter.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.Json;
using System.Text.Json.Serialization;
using SlideFiller.Domain.Generation.Recipes;

namespace SlideFiller.Infrastructure.Generation.Serialization;

/// <summary>Reads a <see cref="Recipe" /> from untrusted JSON, with every null collection replaced by an empty one.</summary>
internal sealed class RecipeJsonConverter : JsonConverter<Recipe>
{
	public override Recipe Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
	{
		var raw = JsonSerializer.Deserialize<Raw>(ref reader, options)!;
		return new Recipe(raw.Mappings).Normalized();
	}

	public override void Write(Utf8JsonWriter writer, Recipe value, JsonSerializerOptions options)
	{
		JsonSerializer.Serialize(writer, new Raw(value.Mappings), options);
	}

	private sealed record Raw(IReadOnlyList<Mapping> Mappings);
}
