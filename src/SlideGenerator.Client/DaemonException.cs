/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Client
 * File: DaemonException.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Client;

/// <summary>The daemon refused or failed a request.</summary>
/// <param name="code">One of the <c>RpcContract</c> error codes.</param>
/// <param name="message">What the daemon said.</param>
public sealed class DaemonException(int code, string message) : Exception(message)
{
	/// <summary>One of the <c>RpcContract</c> error codes.</summary>
	public int Code { get; } = code;
}
