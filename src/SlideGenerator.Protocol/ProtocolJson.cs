/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Protocol
 * File: ProtocolJson.cs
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
using SlideGenerator.Infrastructure.Generation.Serialization;

namespace SlideGenerator.Protocol;

/// <summary>The JSON options of message bodies: the same shapes the workflow state codec stores.</summary>
public static class ProtocolJson
{
	/// <summary>Enums as strings plus the recipe converters; shared by both ends of the pipe.</summary>
	public static JsonSerializerOptions Options { get; } = Create();

	private static JsonSerializerOptions Create()
	{
		var options = new JsonSerializerOptions();
		options.Converters.Add(new JsonStringEnumConverter());
		options.Converters.Add(new ReadOnlySetJsonConverterFactory());
		options.Converters.Add(new RoiOptionJsonConverter());
		options.Converters.Add(new RowFilterJsonConverter());
		options.Converters.Add(new ImageEditInstructionJsonConverter());
		var resolver = new DefaultJsonTypeInfoResolver();
		resolver.Modifiers.Add(ImageEditInstructionJsonConverter.ConfigureModel);
		options.TypeInfoResolver = resolver;
		options.MakeReadOnly();
		return options;
	}
}