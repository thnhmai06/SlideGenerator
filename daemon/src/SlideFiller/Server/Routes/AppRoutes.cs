/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller
 * File: AppRoutes.cs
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
using SlideFiller.Domain.Settings;
using SlideFiller.Protocol.Contract;
using SlideFiller.Shared;
using Settings = SlideFiller.Protocol.Contract.Settings;
using UpdateState = SlideFiller.Protocol.Contract.UpdateState;

namespace SlideFiller.Server.Routes;

/// <summary>The requests about the settings, the updates and the daemon itself.</summary>
internal static class AppRoutes
{
	public static void Add(Router router, ISender sender, Latest<Settings> settings, Latest<UpdateState> update,
		DaemonInfo info, ShutdownSignal shutdown)
	{
		router.Do<Empty, SettingsSnapshot>("settings.get", _ =>
		{
			var (revision, value) = settings.Get();
			return Task.FromResult(new SettingsSnapshot(revision, value));
		});
		router.Do<Empty, Settings>("settings.getDefaults", async _ =>
			WireModels.Of(await sender.Send(new GetDefaultSettings()).ConfigureAwait(false)));
		router.Do<SettingPatch, Empty>("settings.update", async patch =>
		{
			(await sender.Send(new Application.Settings.Messages.UpdateSettings(patch)).ConfigureAwait(false)).Require();
			return new Empty();
		});
		router.Do<Empty, UpdateSnapshot>("update.get", _ =>
		{
			var (revision, value) = update.Get();
			return Task.FromResult(new UpdateSnapshot(revision, value));
		});
		router.Do<Empty, Empty>("update.check", async _ =>
		{
			await sender.Send(new CheckUpdate()).ConfigureAwait(false);
			return new Empty();
		});
		router.Do<Empty, Empty>("update.download", async _ =>
		{
			await sender.Send(new DownloadUpdate()).ConfigureAwait(false);
			return new Empty();
		});
		router.Do<Empty, DaemonInfo>("daemon.getInfo", _ => Task.FromResult(info));
		router.Do<Empty, Empty>("daemon.shutdown", _ =>
		{
			shutdown.Request();
			return Task.FromResult(new Empty());
		});
	}
}
