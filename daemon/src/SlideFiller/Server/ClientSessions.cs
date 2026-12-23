/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller
 * File: ClientSessions.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Collections.Concurrent;
using System.Text.Json;
using SlideFiller.Protocol.Contract;

namespace SlideFiller.Server;

/// <summary>The clients connected right now.</summary>
internal sealed class ClientSessions
{
	private readonly ConcurrentDictionary<ClientSession, byte> _sessions = new();

	/// <summary>How many clients are connected.</summary>
	public int Count => _sessions.Count;

	/// <summary>Every session, for shutdown.</summary>
	public IReadOnlyCollection<ClientSession> All => [.. _sessions.Keys];

	/// <summary>Registers a session.</summary>
	/// <param name="session">The session.</param>
	public void Add(ClientSession session)
	{
		_sessions[session] = 0;
	}

	/// <summary>Forgets a session.</summary>
	/// <param name="session">The session.</param>
	public void Remove(ClientSession session)
	{
		_sessions.TryRemove(session, out _);
	}

	/// <summary>Copies an event to every session.</summary>
	/// <param name="wire">The event.</param>
	public void Broadcast(WireEvent wire)
	{
		foreach (var session in _sessions.Keys)
			session.Enqueue(wire);
	}

	/// <summary>Writes an event in its wire form and copies it to every session.</summary>
	/// <param name="name">The catalog name.</param>
	/// <param name="event">The event of the contract.</param>
	public void Send(string name, object @event)
	{
		Broadcast(new WireEvent(name,
			JsonSerializer.SerializeToElement(@event, @event.GetType(), ProtocolJson.Options)));
	}
}
