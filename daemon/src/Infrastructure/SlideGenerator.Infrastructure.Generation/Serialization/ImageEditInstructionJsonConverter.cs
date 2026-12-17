/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Generation
 * File: ImageEditInstructionJsonConverter.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Domain.Documents.Workbooks;
using SlideGenerator.Domain.Generation.Recipes;
using SlideGenerator.Domain.Images.Cropping;

namespace SlideGenerator.Infrastructure.Generation.Serialization;

/// <summary>
///     Reads and writes <see cref="ImageEditInstruction" /> as <c>{"roiOptions":[...]}</c> and reads a JSON
///     <c>null</c> as the default value, because a struct cannot be null.
/// </summary>
internal sealed class ImageEditInstructionJsonConverter : JsonConverter<ImageEditInstruction>
{
	private static readonly string[] InstructionOrder =
		["placeholders", "shapes", "columns", "edit", "fallbackImagePath"];

	/// <inheritdoc />
	public override bool HandleNull => true;

	/// <inheritdoc />
	public override ImageEditInstruction Read(ref Utf8JsonReader reader, Type typeToConvert,
		JsonSerializerOptions options)
	{
		if (reader.TokenType == JsonTokenType.Null) return default;
		var raw = JsonSerializer.Deserialize<Raw>(ref reader, options);
		return new ImageEditInstruction(raw?.RoiOptions ?? []);
	}

	/// <inheritdoc />
	public override void Write(Utf8JsonWriter writer, ImageEditInstruction value, JsonSerializerOptions options)
	{
		JsonSerializer.Serialize(writer, new Raw(value.RoiOptions), options);
	}

	/// <summary>
	///     Type-info modifier that writes an <see cref="Instruction" />'s properties in the order of its
	///     constructor instead of the base class first, and skips the properties of a document identifier that are
	///     derived from its path (they are not stored, and reading them can throw).
	/// </summary>
	internal static void ConfigureModel(JsonTypeInfo info)
	{
		if (info.Type == typeof(WorkbookIdentifier) || info.Type == typeof(PresentationIdentifier))
		{
			info.Properties.Remove(info.Properties.Single(p =>
				string.Equals(p.Name, "type", StringComparison.OrdinalIgnoreCase)));
			return;
		}

		if (!typeof(Instruction).IsAssignableFrom(info.Type)) return;
		foreach (var property in info.Properties)
			property.Order = Array.FindIndex(InstructionOrder,
				name => string.Equals(name, property.Name, StringComparison.OrdinalIgnoreCase));
	}

	private sealed record Raw(IReadOnlyList<RoiOption>? RoiOptions);
}