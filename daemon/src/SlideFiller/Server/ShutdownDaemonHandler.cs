/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller
 * File: ShutdownDaemonHandler.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideFiller.Protocol;

namespace SlideFiller.Server;

/// <summary>Signals the stop and returns at once: awaiting it would wait for the session that carries this very reply.</summary>
internal sealed class ShutdownDaemonHandler(ShutdownSignal signal) : IRequestHandler<ShutdownDaemon>
{
	/// <inheritdoc />
	public ValueTask<Unit> Handle(ShutdownDaemon request, CancellationToken ct)
	{
		signal.Request();
		return ValueTask.FromResult(Unit.Value);
	}
}
