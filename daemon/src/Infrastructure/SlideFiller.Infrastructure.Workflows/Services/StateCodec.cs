/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows
 * File: StateCodec.cs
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
using SlideFiller.Application.Workflows.Ports;

namespace SlideFiller.Infrastructure.Workflows.Services;

/// <summary>Serializes job states and workflow inputs as JSON, with every converter registered in DI.</summary>
internal sealed class StateCodec : IStateCodec
{
	private readonly JsonSerializerOptions _options;

	/// <summary>Creates the codec.</summary>
	/// <param name="converters">The converters of the types the workflows store.</param>
	/// <param name="modifiers">The changes to how a type is read and written.</param>
	public StateCodec(IEnumerable<JsonConverter> converters, IEnumerable<Action<JsonTypeInfo>> modifiers)
	{
		_options = new JsonSerializerOptions();
		_options.Converters.Add(new JsonStringEnumConverter());
		foreach (var converter in converters) _options.Converters.Add(converter);
		var resolver = new DefaultJsonTypeInfoResolver();
		foreach (var modifier in modifiers) resolver.Modifiers.Add(modifier);
		_options.TypeInfoResolver = resolver;
	}

	/// <inheritdoc />
	public string Write<T>(T value)
	{
		return JsonSerializer.Serialize(value, _options);
	}

	/// <inheritdoc />
	public T Read<T>(string json)
	{
		return JsonSerializer.Deserialize<T>(json, _options) ?? throw new JsonException("The stored state is empty.");
	}

	/// <inheritdoc />
	public string Write(object value, Type type)
	{
		return JsonSerializer.Serialize(value, type, _options);
	}

	/// <inheritdoc />
	public object Read(Type type, string json)
	{
		return JsonSerializer.Deserialize(json, type, _options) ??
		       throw new JsonException("The stored state is empty.");
	}
}