/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Updates
 * File: UpdateMessages.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Domain.Updates;

namespace SlideFiller.Application.Updates.Messages;

/// <summary>Gets the state of the update of the app.</summary>
public sealed record GetUpdate : IRequest<UpdateState>;

/// <summary>Starts looking for a release.</summary>
public sealed record CheckUpdate : IRequest;

/// <summary>Starts downloading the release found.</summary>
public sealed record DownloadUpdate : IRequest;

/// <summary>The state of the update changed.</summary>
/// <param name="Update">The state now.</param>
public sealed record UpdateChanged(UpdateState Update) : Event;
