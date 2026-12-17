/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Workflows
 * File: IStateCodec.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Application.Workflows.Ports;

/// <summary>Turns job states and workflow inputs into text and back. Application code has no serializer of its own.</summary>
public interface IStateCodec
{
	/// <summary>Serializes a value.</summary>
	string Write<T>(T value);

	/// <summary>Deserializes a value written by <see cref="Write{T}" />.</summary>
	T Read<T>(string json);

	/// <summary>Serializes a value whose type is only known at run time.</summary>
	string Write(object value, Type type);

	/// <summary>Deserializes a value written by <see cref="Write(object, Type)" />.</summary>
	object Read(Type type, string json);
}