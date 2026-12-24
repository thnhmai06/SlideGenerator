/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation.Tests
 * File: SaveClockTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideFiller.Application.Generation.Logic;
using Xunit;

namespace SlideFiller.Application.Generation.Tests.Unit;

/// <summary>When the working file is due to be saved.</summary>
public sealed class SaveClockTests
{
	/// <summary>Before anything was saved the shortest pause applies.</summary>
	[Fact]
	public void IsDue_NothingSavedYet_AfterThirtySeconds()
	{
		var time = new StepTime();
		var clock = new SaveClock(time);

		time.Advance(TimeSpan.FromSeconds(29.9));
		clock.IsDue.Should().BeFalse();
		time.Advance(TimeSpan.FromSeconds(0.1));
		clock.IsDue.Should().BeTrue();
	}

	/// <summary>The pause is twenty times the last save, within its limits.</summary>
	/// <param name="took">How long the save took, in seconds.</param>
	/// <param name="pause">The pause that follows, in seconds.</param>
	[Theory]
	[InlineData(0, 30)]
	[InlineData(1, 30)]
	[InlineData(2, 40)]
	[InlineData(10, 200)]
	[InlineData(15, 300)]
	[InlineData(60, 300)]
	public void IsDue_AfterASave_FollowsItsLength(int took, int pause)
	{
		var time = new StepTime();
		var clock = new SaveClock(time);

		clock.Time(() => time.Advance(TimeSpan.FromSeconds(took)));

		time.Advance(TimeSpan.FromSeconds(pause - 0.1));
		clock.IsDue.Should().BeFalse();
		time.Advance(TimeSpan.FromSeconds(0.1));
		clock.IsDue.Should().BeTrue();
	}

	private sealed class StepTime : TimeProvider
	{
		private long _now;

		public override long TimestampFrequency => TimeSpan.TicksPerSecond;

		public override long GetTimestamp()
		{
			return _now;
		}

		public void Advance(TimeSpan by)
		{
			_now += by.Ticks;
		}
	}
}
