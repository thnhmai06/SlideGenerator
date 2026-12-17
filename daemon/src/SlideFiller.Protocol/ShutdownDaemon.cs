/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Protocol
 * File: ShutdownDaemon.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;

namespace SlideFiller.Protocol;

/// <summary>
///     Asks the daemon to stop: it stops serving, pauses every running workflow, flushes the store and exits with code 0.
///     The daemon answers only by signalling the stop, so the pipe may close before the reply arrives. A client therefore
///     treats a closed pipe as success, and asking twice is harmless. Nothing resumes by itself at the next start.
/// </summary>
public sealed record ShutdownDaemon : IRequest;
