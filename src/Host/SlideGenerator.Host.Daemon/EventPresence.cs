/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Host.Daemon
 * File: EventPresence.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideGenerator.Application.Workflows.Messages;

namespace SlideGenerator.Host.Daemon;

/// <summary>
///     Does nothing. Mediator hands a notification to the <see cref="BroadcastPublisher" /> only when it has at least one
///     handler, and events have no local handler yet; this one stands for them all.
/// </summary>
internal sealed class EventPresence<TEvent> : INotificationHandler<TEvent> where TEvent : Event
{
	/// <inheritdoc />
	public ValueTask Handle(TEvent notification, CancellationToken cancellationToken)
	{
		return ValueTask.CompletedTask;
	}
}
