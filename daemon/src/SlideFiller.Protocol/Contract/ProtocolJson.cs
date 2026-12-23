/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Protocol
 * File: ProtocolJson.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using SlideFiller.Domain.Settings;

namespace SlideFiller.Protocol.Contract;

/// <summary>How the types of the contract are written and read.</summary>
public static class ProtocolJson
{
	/// <summary>
	///	 camelCase names, enums as PascalCase strings, a required field or a non-null one must be there. Text is
	///	 escaped only where JSON needs it, so it stays readable in a log file.
	/// </summary>
	public static JsonSerializerOptions Options { get; } = Create();

	private static JsonSerializerOptions Create()
	{
		var options = new JsonSerializerOptions
		{
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
			RespectNullableAnnotations = true,
			RespectRequiredConstructorParameters = true,
			AllowOutOfOrderMetadataProperties = true,
			Converters =
			{
				new JsonStringEnumConverter(null, false),
				new NamedConverter<LogContent>(),
				new NamedConverter<Problem>()
			},
			TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { ReadAsPatch } }
		};
		options.MakeReadOnly();
		return options;
	}

	// A change of settings refuses what it does not know and writes only what it changes.
	private static void ReadAsPatch(JsonTypeInfo info)
	{
		if (info.Type != typeof(SettingPatch) && info.Type.DeclaringType != typeof(SettingPatch)) return;
		if (info.Kind != JsonTypeInfoKind.Object) return;

		info.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
		foreach (var property in info.Properties)
			property.ShouldSerialize = static (_, value) => value is not null;
	}

	// Many names share one shape, so the name is looked up instead of being a discriminator of the serializer.
	private sealed class NamedConverter<T> : JsonConverter<T> where T : LogContent
	{
		public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
		{
			using var document = JsonDocument.ParseValue(ref reader);
			var root = document.RootElement;
			if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("type", out var type) ||
				type.ValueKind != JsonValueKind.String)
				throw new JsonException("An object with a type was expected.");

			var name = type.GetString()!;
			var content = typeof(T) == typeof(LogContent);
			if (!ProblemNames.Problems.TryGetValue(name, out var shape) &&
				!(content && ProblemNames.Contents.TryGetValue(name, out shape)))
				shape = !content || root.TryGetProperty("message", out _)
					? typeof(PlainProblem)
					: typeof(PlainContent);

			return (T)root.Deserialize(shape, options)!;
		}

		public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
		{
			JsonSerializer.Serialize(writer, value, value.GetType(), options);
		}
	}
}
