/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: EventPublisher.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideGenerator.Application.Workflows.Messages;
using SlideGenerator.Application.Workflows.Ports;

namespace SlideGenerator.Application.Workflows.Services;

/// <summary>
///     Publishes events through Mediator. The publisher is resolved lazily because the handlers of an event may
///     depend on the objects that raise it.
/// </summary>
/// <param name="publisher">Mediator's publisher.</param>
/// <param name="clock">Stamps the event when it is published.</param>
public sealed class EventPublisher(Lazy<IPublisher> publisher, TimeProvider clock) : IEventPublisher
{
	/// <inheritdoc />
	public void Publish(Event @event)
	{
		var published = publisher.Value.Publish(@event with { Timestamp = clock.GetUtcNow() });
		if (!published.IsCompletedSuccessfully)
			throw new InvalidOperationException("Publishing an event must only queue its delivery.");
	}
}
