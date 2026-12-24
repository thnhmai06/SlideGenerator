/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Settings
 * File: SettingHandlers.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideFiller.Application.Settings.Messages;
using SlideFiller.Application.Settings.Ports;
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Domain.Settings;
using SlideFiller.Shared;

namespace SlideFiller.Application.Settings.Handlers;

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
	: IRequestHandler<UpdateSettings, Result<Setting>>
{
	/// <inheritdoc />
	public async ValueTask<Result<Setting>> Handle(UpdateSettings request, CancellationToken ct)
	{
		return await settings.Update(request.Patch, setting => events.Publish(new SettingsChanged(setting)))
			.ConfigureAwait(false);
	}
}

/// <summary>Handles <see cref="GetDefaultSettings" />.</summary>
public sealed class GetDefaultSettingsHandler : IRequestHandler<GetDefaultSettings, Setting>
{
	/// <inheritdoc />
	public ValueTask<Setting> Handle(GetDefaultSettings request, CancellationToken ct)
	{
		return ValueTask.FromResult(new Setting());
	}
}
