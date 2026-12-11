/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Host.Daemon
 * File: DaemonOptions.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Protocol;

namespace SlideGenerator.Host.Daemon;

/// <summary>How the daemon listens.</summary>
public sealed record DaemonOptions
{
	/// <summary>The pipe to listen on.</summary>
	public string PipeName { get; init; } = Protocol.PipeName.Current;

	/// <summary>How many events a client may fall behind before it is disconnected.</summary>
	internal int ChannelCapacity { get; init; } = 10_000;
}
