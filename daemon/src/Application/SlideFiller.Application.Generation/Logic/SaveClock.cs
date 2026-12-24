/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: SaveClock.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Application.Generation.Logic;

// Saving goes through every slide in memory, so the pause between two saves follows how long the last one took.
internal sealed class SaveClock(TimeProvider time)
{
	private static readonly TimeSpan Shortest = TimeSpan.FromSeconds(30);
	private static readonly TimeSpan Longest = TimeSpan.FromMinutes(5);
	private long _since = time.GetTimestamp();
	private TimeSpan _pause = Shortest;

	public bool IsDue => time.GetElapsedTime(_since) >= _pause;

	public void Time(Action save)
	{
		var started = time.GetTimestamp();
		save();
		var took = time.GetElapsedTime(started);
		_since = time.GetTimestamp();
		_pause = TimeSpan.FromTicks(Math.Clamp(20 * took.Ticks, Shortest.Ticks, Longest.Ticks));
	}
}
