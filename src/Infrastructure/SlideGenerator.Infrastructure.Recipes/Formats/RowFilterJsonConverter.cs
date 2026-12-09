/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Recipes
 * File: RowFilterJsonConverter.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */
using System.Text.Json;
using System.Text.Json.Serialization;
using SlideGenerator.Domain.Recipes;

namespace SlideGenerator.Infrastructure.Recipes.Formats;

/// <summary>
///     STJ converter for the polymorphic <see cref="RowFilter" /> hierarchy, keyed by a <c>"mode"</c> discriminator
///     that holds a <see cref="RowFilterMode" /> name.
/// </summary>
internal sealed class RowFilterJsonConverter : JsonConverter<RowFilter>
{
	/// <inheritdoc />
	public override RowFilter Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
	{
		using var doc = JsonDocument.ParseValue(ref reader);
		var root = doc.RootElement;
		var mode = root.TryGetProperty("mode", out var modeProp)
			? modeProp.GetString() ?? throw new JsonException("'mode' discriminator is null.")
			: throw new JsonException("Missing 'mode' discriminator in RowFilter.");

		return mode switch
		{
			nameof(RowFilterMode.All) => new AllRowFilter(),
			nameof(RowFilterMode.IndexRange) => new IndexRangeFilter(
				root.GetProperty("start").GetInt32(), root.GetProperty("end").GetInt32()),
			nameof(RowFilterMode.PartitionBlock) => new PartitionBlockFilter(
				root.GetProperty("partitionIndex").GetInt32(), root.GetProperty("partitionCount").GetInt32()),
			_ => throw new JsonException($"Unknown RowFilter mode: '{mode}'.")
		};
	}

	/// <inheritdoc />
	public override void Write(Utf8JsonWriter writer, RowFilter value, JsonSerializerOptions options)
	{
		writer.WriteStartObject();
		writer.WriteString("mode", value.Mode.ToString());
		switch (value)
		{
			case AllRowFilter:
				break;
			case IndexRangeFilter range:
				writer.WriteNumber("start", range.Start);
				writer.WriteNumber("end", range.End);
				break;
			case PartitionBlockFilter block:
				writer.WriteNumber("partitionIndex", block.PartitionIndex);
				writer.WriteNumber("partitionCount", block.PartitionCount);
				break;
			default:
				throw new JsonException($"Unsupported RowFilter subtype: {value.GetType().Name}.");
		}

		writer.WriteEndObject();
	}
}
