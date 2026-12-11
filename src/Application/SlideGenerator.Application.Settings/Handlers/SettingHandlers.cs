/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Settings
 * File: SettingHandlers.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideGenerator.Application.Settings.Messages;
using SlideGenerator.Application.Settings.Ports;
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Domain.Settings;

namespace SlideGenerator.Application.Settings.Handlers;

/// <summary>Handles <see cref="GetSettings" />.</summary>
public sealed class GetSettingsHandler(ISettingProvider settings) : IRequestHandler<GetSettings, Setting>
{
	/// <inheritdoc />
	public ValueTask<Setting> Handle(GetSettings request, CancellationToken ct)
	{
		return ValueTask.FromResult(settings.Current);
	}
}

/// <summary>Handles <see cref="UpdateSettings" />.</summary>
public sealed class UpdateSettingsHandler(ISettingManager settings, IEventPublisher events)
	: IRequestHandler<UpdateSettings>
{
	/// <inheritdoc />
	public async ValueTask<Unit> Handle(UpdateSettings request, CancellationToken ct)
	{
		await settings.Update(request.Setting).ConfigureAwait(false);
		events.Publish(new SettingsChanged(settings.Current));
		return Unit.Value;
	}
}

/// <summary>Handles <see cref="ResetSettings" />.</summary>
public sealed class ResetSettingsHandler(ISettingManager settings, IEventPublisher events)
	: IRequestHandler<ResetSettings, Setting>
{
	/// <inheritdoc />
	public async ValueTask<Setting> Handle(ResetSettings request, CancellationToken ct)
	{
		await settings.ResetToDefaults().ConfigureAwait(false);
		events.Publish(new SettingsChanged(settings.Current));
		return settings.Current;
	}
}
