/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Protocol
 * File: RpcContract.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Protocol;

/// <summary>The names and error codes of the JSON-RPC surface shared by the daemon and its clients.</summary>
public static class RpcContract
{
	/// <summary>Client to daemon request: <c>send(string message, JsonElement body) → JsonElement</c>.</summary>
	public const string SendMethod = "send";

	/// <summary>Daemon to client notification: <c>event(string type, JsonElement body)</c>.</summary>
	public const string EventMethod = "event";

	/// <summary>The message name is not in the <see cref="MessageCatalog" />.</summary>
	public const int UnknownMessage = 1001;

	/// <summary>The body does not deserialize to the message.</summary>
	public const int InvalidBody = 1002;

	/// <summary>The handler of the message failed.</summary>
	public const int HandlerFailed = 1003;
}
