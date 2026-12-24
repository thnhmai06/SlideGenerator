/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Generation.Tests
 * File: ContinuationTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideFiller.Domain.Generation.Jobs;
using Xunit;

namespace SlideFiller.Domain.Generation.Tests;

/// <summary>Where a job goes on, one case for each state of what is saved and what exists.</summary>
public sealed class ContinuationTests
{
	/// <summary>Each case gives one decision.</summary>
	/// <param name="saved">Slides saved by the state.</param>
	/// <param name="records">Records to make now.</param>
	/// <param name="slides">Slides in the working file; -1 when there is none or it cannot be read.</param>
	/// <param name="done">Whether the result of this job is in place.</param>
	/// <param name="expected">The decision, as text.</param>
	[Theory]
	[InlineData(0, 32, -1, false, "NewFile { StartedOver = False }")]
	[InlineData(0, 32, 7, false, "NewFile { StartedOver = False }")]
	[InlineData(9, 32, 9, false, "GoOn { Kept = 9, Dropped = 0 }")]
	[InlineData(9, 32, 12, false, "GoOn { Kept = 9, Dropped = 3 }")]
	[InlineData(9, 32, 5, false, "GoOn { Kept = 5, Dropped = 0 }")]
	[InlineData(9, 32, 0, false, "NewFile { StartedOver = True }")]
	[InlineData(9, 32, -1, false, "NewFile { StartedOver = True }")]
	[InlineData(32, 32, 32, false, "Move { Kept = 32, Dropped = 0 }")]
	[InlineData(32, 32, -1, true, "Done { }")]
	[InlineData(32, 32, -1, false, "NewFile { StartedOver = True }")]
	[InlineData(9, 50, 9, false, "GoOn { Kept = 9, Dropped = 0 }")]
	[InlineData(9, 20, 9, false, "GoOn { Kept = 9, Dropped = 0 }")]
	[InlineData(9, 5, 9, false, "Move { Kept = 9, Dropped = 0 }")]
	[InlineData(9, 0, 9, false, "Move { Kept = 9, Dropped = 0 }")]
	[InlineData(9, 5, 12, false, "Move { Kept = 9, Dropped = 3 }")]
	[InlineData(9, 5, 7, false, "Move { Kept = 7, Dropped = 0 }")]
	[InlineData(9, 5, -1, false, "NewFile { StartedOver = True }")]
	[InlineData(9, 5, -1, true, "Done { }")]
	[InlineData(32, 50, -1, true, "NewFile { StartedOver = True }")]
	[InlineData(9, 0, -1, false, "NothingToCreate { }")]
	[InlineData(0, 0, -1, false, "NothingToCreate { }")]
	[InlineData(0, 0, 4, false, "NothingToCreate { }")]
	public void Of_SavedAndExisting_GivesTheDecision(int saved, int records, int slides, bool done, string expected)
	{
		Continuation.Of(saved, records, slides < 0 ? null : slides, done).ToString().Should().Be(expected);
	}
}
