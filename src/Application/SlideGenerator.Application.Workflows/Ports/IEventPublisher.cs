/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: IEventPublisher.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Workflows.Messages;

namespace SlideGenerator.Application.Workflows.Ports;

/// <summary>Where objects publish their events. Never blocks the caller.</summary>
public interface IEventPublisher
{
	/// <summary>Publishes an event to every subscriber.</summary>
	void Publish(Event @event);
}
