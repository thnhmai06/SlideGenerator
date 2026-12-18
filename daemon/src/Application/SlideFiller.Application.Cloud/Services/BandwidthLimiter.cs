/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Cloud
 * File: BandwidthLimiter.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Collections.Immutable;
using Microsoft.Extensions.Logging;

namespace SlideFiller.Application.Cloud.Services;

/// <summary>
///     Paces every download of the daemon so that together they stay under one bytes-per-second limit. A caller
///     reserves the time its bytes take and sleeps until that slot starts; no lock is held while it sleeps.
/// </summary>
internal sealed class BandwidthLimiter(TimeProvider time)
{
	private readonly Lock _gate = new();
	private long _free; // timestamp at which the reserved time ends

	/// <summary>
	///     Waits until <paramref name="bytes" /> may count against <paramref name="bytesPerSecond" />. The limit is
	///     given on every call, so a change applies to the next chunk of every running download.
	/// </summary>
	/// <param name="bytes">The bytes just read.</param>
	/// <param name="bytesPerSecond">The limit for the whole daemon; 0 means unlimited and never waits.</param>
	/// <param name="cancellationToken">Token to stop waiting.</param>
	public async ValueTask WaitAsync(int bytes, long bytesPerSecond, CancellationToken cancellationToken)
	{
		if (bytesPerSecond <= 0) return;

		TimeSpan wait;
		lock (_gate)
		{
			var now = time.GetTimestamp();
			var start = Math.Max(_free, now);
			_free = start + (long)((double)bytes / bytesPerSecond * time.TimestampFrequency);
			wait = time.GetElapsedTime(now, start);
		}

		if (wait > TimeSpan.Zero)
			await Task.Delay(wait, time, cancellationToken).ConfigureAwait(false);
	}
}
