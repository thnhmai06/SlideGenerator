/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Workflows.Tests
 * File: StateCodecTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideGenerator.Infrastructure.Workflows.Services;
using Xunit;

namespace SlideGenerator.Infrastructure.Workflows.Tests.Unit;

/// <summary>Tests of <see cref="StateCodec" />.</summary>
public sealed class StateCodecTests
{
	private readonly StateCodec _codec = new([], []);

	/// <summary>A record struct survives a round trip.</summary>
	[Fact]
	public void Read_AfterWriteOfRecordStruct_ReturnsEqualValue()
	{
		_codec.Read<Point>(_codec.Write(new Point(3, 4))).Should().Be(new Point(3, 4));
	}

	/// <summary>A record with an enum, a nullable and a list survives a round trip, and the enum is stored as text.</summary>
	[Fact]
	public void Read_AfterWriteOfRecord_ReturnsEqualValueAndEnumIsText()
	{
		var value = new Sample(Color.Blue, null, ["a", "b"]);

		var json = _codec.Write(value);

		json.Should().Contain("\"Blue\"");
		_codec.Read<Sample>(json).Should().BeEquivalentTo(value);
	}

	private enum Color
	{
		Red,
		Blue
	}

	private readonly record struct Point(int X, int Y);

	private sealed record Sample(Color Color, int? Count, List<string> Names);
}