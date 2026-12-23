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

using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Domain.Updates;
using SlideFiller.Infrastructure.Generation.Serialization;
using SlideFiller.Shared;

namespace SlideFiller.Protocol;

/// <summary>The JSON options of message bodies: the same shapes the workflow state codec stores.</summary>
public static class ProtocolJson
{
	/// <summary>
	///     Property names in camelCase, enum values as PascalCase strings, plus the recipe converters; shared by both
	///     ends of the pipe.
	/// </summary>
	public static JsonSerializerOptions Options { get; } = Create();

	private static JsonSerializerOptions Create()
	{
		var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
		options.Converters.Add(new JsonStringEnumConverter());
		options.Converters.Add(new ReadOnlySetJsonConverterFactory());
		options.Converters.Add(new RoiOptionJsonConverter());
		options.Converters.Add(new RowFilterJsonConverter());
		options.Converters.Add(new ImageEditInstructionJsonConverter());
		options.Converters.Add(new RecipeJsonConverter());
		var resolver = new DefaultJsonTypeInfoResolver();
		resolver.Modifiers.Add(ImageEditInstructionJsonConverter.ConfigureModel);
		resolver.Modifiers.Add(TagStartResult);
		resolver.Modifiers.Add(TagProblem);
		options.TypeInfoResolver = resolver;
		options.MakeReadOnly();
		return options;
	}

	private static void TagProblem(JsonTypeInfo info)
	{
		if (info.Type != typeof(Problem))
			return;

		var polymorphism = new JsonPolymorphismOptions
		{
			TypeDiscriminatorPropertyName = "type",
			UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization,
			DerivedTypes =
			{
				new JsonDerivedType(typeof(UpdateProblem.CheckFailed), "Update.CheckFailed"),
				new JsonDerivedType(typeof(UpdateProblem.DownloadFailed), "Update.DownloadFailed")
			}
		};
		foreach (var (name, type) in ProblemJsonConverter.Types)
			polymorphism.DerivedTypes.Add(new JsonDerivedType(type, name));
		info.PolymorphismOptions = polymorphism;
	}

	// Application stays free of JSON attributes, so the cases of StartResult are named here.
	private static void TagStartResult(JsonTypeInfo info)
	{
		if (info.Type != typeof(StartResult))
			return;

		info.PolymorphismOptions = new JsonPolymorphismOptions
		{
			TypeDiscriminatorPropertyName = "type",
			UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization,
			DerivedTypes =
			{
				new JsonDerivedType(typeof(StartResult.Started), nameof(StartResult.Started)),
				new JsonDerivedType(typeof(StartResult.Blocked), nameof(StartResult.Blocked))
			}
		};
	}
}