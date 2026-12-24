/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Client
 * File: DaemonException.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Protocol.Contract;

namespace SlideFiller.Client;

/// <summary>The daemon refused or failed a request.</summary>
/// <param name="code">One of the <c>RpcContract</c> error codes.</param>
/// <param name="problem">What went wrong; a type this library does not know keeps its type and message.</param>
public sealed class DaemonException(int code, Problem problem) : Exception(problem.Message)
{
	/// <summary>One of the <c>RpcContract</c> error codes.</summary>
	public int Code { get; } = code;

	/// <summary>What went wrong, as data.</summary>
	public Problem Problem { get; } = problem;
}
