/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Generation
 * File: RoiOptionJsonConverter.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SlideGenerator.Domain.Images.Cropping;

namespace SlideGenerator.Infrastructure.Generation.Serialization;

/// <summary>
///     STJ converter for the polymorphic <see cref="RoiOption" /> hierarchy, keyed by a <c>"type"</c> discriminator
///     (the same shape as the <c>Jobs</c> JSON columns). Reads the lossy legacy shape (<c>{"mode":"Anchor"}</c>,
///     written before this converter existed) as the option with its default values.
/// </summary>
internal sealed class RoiOptionJsonConverter : JsonConverter<RoiOption>
{
	/// <inheritdoc />
	public override RoiOption Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
	{
		using var doc = JsonDocument.ParseValue(ref reader);
		var root = doc.RootElement;
		var typeName = (root.TryGetProperty("type", out var typeProp) || root.TryGetProperty("mode", out typeProp)
			               ? typeProp.GetString()
			               : null)
		               ?? throw new JsonException("Missing 'type' discriminator in RoiOption.");

		return typeName switch
		{
			"Anchor" => new AnchorOption
			{
				Type = ReadEnum(root, "anchorType", AnchorType.Image),
				Ratio = ReadVector2(root, "anchorRatio", Vector2.Zero),
				Pivot = ReadVector2(root, "pivot", new Vector2(0.5f, 0.5f))
			},
			"Interest" => new InterestOption
			{
				Type = ReadEnum(root, "interestType", InterestType.Attention)
			},
			_ => throw new JsonException($"Unknown RoiOption type: '{typeName}'.")
		};
	}

	/// <inheritdoc />
	public override void Write(Utf8JsonWriter writer, RoiOption value, JsonSerializerOptions options)
	{
		writer.WriteStartObject();
		switch (value)
		{
			case AnchorOption anchor:
				writer.WriteString("type", "Anchor");
				writer.WriteString("anchorType", anchor.Type.ToString());
				WriteVector2(writer, "anchorRatio", anchor.Ratio);
				WriteVector2(writer, "pivot", anchor.Pivot);
				break;
			case InterestOption interest:
				writer.WriteString("type", "Interest");
				writer.WriteString("interestType", interest.Type.ToString());
				break;
			default:
				throw new JsonException($"Unsupported RoiOption subtype: {value.GetType().Name}.");
		}

		writer.WriteEndObject();
	}

	private static TEnum ReadEnum<TEnum>(JsonElement root, string propertyName, TEnum defaultValue)
		where TEnum : struct, Enum
	{
		if (!root.TryGetProperty(propertyName, out var el)) return defaultValue;
		return el.ValueKind == JsonValueKind.String && Enum.TryParse<TEnum>(el.GetString(), true, out var value) &&
		       Enum.IsDefined(value)
			? value
			: throw new JsonException($"Invalid value for '{propertyName}' in RoiOption.");
	}

	private static float ReadFloat(JsonElement el, string propertyName, float defaultValue)
	{
		if (!el.TryGetProperty(propertyName, out var value)) return defaultValue;
		return value.ValueKind == JsonValueKind.Number && value.GetSingle() is var number && float.IsFinite(number)
			? number
			: throw new JsonException($"Invalid number for '{propertyName}' in RoiOption.");
	}

	private static Vector2 ReadVector2(JsonElement root, string propertyName, Vector2 defaultValue)
	{
		if (!root.TryGetProperty(propertyName, out var el)) return defaultValue;
		return new Vector2(ReadFloat(el, "x", defaultValue.X), ReadFloat(el, "y", defaultValue.Y));
	}

	private static void WriteVector2(Utf8JsonWriter writer, string propertyName, Vector2 v)
	{
		writer.WriteStartObject(propertyName);
		writer.WriteNumber("x", v.X);
		writer.WriteNumber("y", v.Y);
		writer.WriteEndObject();
	}
}