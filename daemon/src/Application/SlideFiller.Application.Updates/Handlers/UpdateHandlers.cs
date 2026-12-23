/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Updates
 * File: UpdateHandlers.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideFiller.Application.Settings.Messages;
using SlideFiller.Application.Updates.Messages;
using SlideFiller.Application.Updates.Services;
using SlideFiller.Domain.Updates;

namespace SlideFiller.Application.Updates.Handlers;

/// <summary>Answers with the state of the update.</summary>
public sealed class GetUpdateHandler(Updater updater) : IRequestHandler<GetUpdate, UpdateState>
{
	/// <inheritdoc />
	public ValueTask<UpdateState> Handle(GetUpdate request, CancellationToken cancellationToken)
	{
		return ValueTask.FromResult(updater.State);
	}
}

/// <summary>Starts a check and answers at once.</summary>
public sealed class CheckUpdateHandler(Updater updater) : IRequestHandler<CheckUpdate>
{
	/// <inheritdoc />
	public ValueTask<Unit> Handle(CheckUpdate request, CancellationToken cancellationToken)
	{
		_ = updater.CheckAsync();
		return Unit.ValueTask;
	}
}

/// <summary>Starts a download and answers at once.</summary>
public sealed class DownloadUpdateHandler(Updater updater) : IRequestHandler<DownloadUpdate>
{
	/// <inheritdoc />
	public ValueTask<Unit> Handle(DownloadUpdate request, CancellationToken cancellationToken)
	{
		_ = updater.DownloadAsync();
		return Unit.ValueTask;
	}
}

/// <summary>Lets the updater follow a change of the settings.</summary>
public sealed class WakeUpdaterHandler(Updater updater) : INotificationHandler<SettingsChanged>
{
	/// <inheritdoc />
	public ValueTask Handle(SettingsChanged notification, CancellationToken cancellationToken)
	{
		updater.Wake();
		return ValueTask.CompletedTask;
	}
}
