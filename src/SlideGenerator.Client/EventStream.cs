/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Client
 * File: EventStream.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Workflows.Messages;

namespace SlideGenerator.Client;

/// <summary>A minimal hot observable of the daemon's events.</summary>
internal sealed class EventStream : IObservable<Event>
{
	private readonly Lock _lock = new();
	private Subscription[] _subscriptions = [];

	/// <inheritdoc />
	public IDisposable Subscribe(IObserver<Event> observer)
	{
		var subscription = new Subscription(this, observer);
		lock (_lock)
		{
			_subscriptions = [.. _subscriptions, subscription];
		}

		return subscription;
	}

	/// <summary>Sends an event to every subscriber; a failing subscriber never blocks the others.</summary>
	/// <param name="@event">The event.</param>
	public void Publish(Event @event)
	{
		foreach (var subscription in Volatile.Read(ref _subscriptions))
			try
			{
				subscription.Observer.OnNext(@event);
			}
			catch
			{
				// A subscriber's own failure is not the stream's.
			}
	}

	private sealed class Subscription(EventStream stream, IObserver<Event> observer) : IDisposable
	{
		public IObserver<Event> Observer { get; } = observer;

		public void Dispose()
		{
			lock (stream._lock)
			{
				stream._subscriptions = [.. stream._subscriptions.Where(s => s != this)];
			}
		}
	}
}
