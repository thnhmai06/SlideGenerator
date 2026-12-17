/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Host.Daemon
 * File: BroadcastPublisher.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.Json;
using Mediator;
using Microsoft.Extensions.Logging;
using SlideGenerator.Application.Workflows.Messages;
using SlideGenerator.Protocol;

namespace SlideGenerator.Host.Daemon;

/// <summary>
///     Delivers an event to the clients and then to the local handlers. It only queues work: publishing never waits for
///     a client or for a handler.
/// </summary>
internal sealed class BroadcastPublisher(ClientSessions sessions, ILogger<BroadcastPublisher> logger)
	: INotificationPublisher
{
	/// <inheritdoc />
	public ValueTask Publish<TNotification>(NotificationHandlers<TNotification> handlers, TNotification notification,
		CancellationToken cancellationToken) where TNotification : INotification
	{
		if (notification is Event @event)
			Broadcast(@event);

		foreach (var handler in handlers)
			_ = Run(handler.Handle(notification, cancellationToken));

		return ValueTask.CompletedTask;
	}

	private void Broadcast(Event @event)
	{
		var type = @event.GetType();
		var name = MessageCatalog.NameOf(type);
		if (name is null)
		{
			logger.LogWarning("The event {Event} is not in the message catalog and was not broadcast.", type.Name);
			return;
		}

		try
		{
			sessions.Broadcast(new WireEvent(name,
				JsonSerializer.SerializeToElement(@event, type, ProtocolJson.Options)));
		}
		catch (Exception exception) when (exception is JsonException or NotSupportedException)
		{
			logger.LogError(exception, "The event {Event} could not be serialized.", type.Name);
		}
	}

	private async Task Run(ValueTask handling)
	{
		try
		{
			await handling.ConfigureAwait(false);
		}
		catch (Exception exception)
		{
			logger.LogError(exception, "An event handler failed.");
		}
	}
}