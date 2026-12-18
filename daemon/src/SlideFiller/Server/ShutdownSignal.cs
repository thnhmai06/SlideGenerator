/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller
 * File: ShutdownSignal.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Server;

/// <summary>Lets a client's request ask the daemon to stop; the daemon's run observes <see cref="Token" />.</summary>
internal sealed class ShutdownSignal
{
	private readonly CancellationTokenSource _source = new();

	/// <summary>Cancelled once a stop was requested.</summary>
	public CancellationToken Token => _source.Token;

	/// <summary>Requests the stop; asking again changes nothing. It never waits for the daemon to stop.</summary>
	public void Request()
	{
		_source.Cancel();
	}
}
