/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller
 * File: Latest.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Server;

/// <summary>A state of the daemon that clients read whole and then follow, under a revision of its own.</summary>
/// <param name="read">Gives the state before the first change of it arrives.</param>
internal sealed class Latest<T>(Func<T> read) where T : class
{
	private readonly Lock _lock = new();
	private long _revision;
	private T? _value;

	/// <summary>The state and the revision it has.</summary>
	public (long Revision, T Value) Get()
	{
		// Read outside the lock: the owner of the state may be telling a change of it right now.
		var first = read();
		lock (_lock)
		{
			return (_revision, _value ??= first);
		}
	}

	/// <summary>Takes a new state and tells it, so that changes leave in the order of their revisions.</summary>
	public void Set(T value, Action<long> tell)
	{
		lock (_lock)
		{
			_value = value;
			tell(++_revision);
		}
	}
}
