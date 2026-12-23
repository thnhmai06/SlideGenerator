/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Updates
 * File: VelopackSource.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Application.Settings.Ports;
using SlideFiller.Application.Updates.Ports;
using SlideFiller.Domain.Updates;
using SlideFiller.Infrastructure.Updates.Adapters;
using Velopack;
using Velopack.Locators;
using Velopack.Sources;
using IUpdateSource = SlideFiller.Application.Updates.Ports.IUpdateSource;

namespace SlideFiller.Infrastructure.Updates.Services;

/// <summary>Reads the releases from GitHub with Velopack.</summary>
internal sealed class VelopackSource(ISettingProvider settings) : IUpdateSource
{
	private const string Repository = "https://github.com/thnhmai06/SlideGenerator";

	// There is no locator, and no manager, in a process that did not start Velopack.
	private readonly Lazy<UpdateManager?> _manager = new(() => VelopackLocator.IsCurrentSet
		? new UpdateManager(new GithubSource(Repository, null, false, new ProxiedDownloader(settings)))
		: null);

	private UpdateInfo? _found;

	/// <inheritdoc />
	public bool IsPackaged => _manager.Value is { IsInstalled: true };

	/// <inheritdoc />
	public Release? Waiting => IsPackaged && _manager.Value!.UpdatePendingRestart is { } asset
		? ToRelease(asset)
		: null;

	/// <inheritdoc />
	public async Task<Release?> CheckAsync(CancellationToken cancellationToken)
	{
		// Velopack's check takes no token, so only the wait for it can be given up.
		_found = await _manager.Value!.CheckForUpdatesAsync().WaitAsync(cancellationToken).ConfigureAwait(false);
		return _found is null ? null : ToRelease(_found.TargetFullRelease);
	}

	/// <inheritdoc />
	public Task DownloadAsync(Action<int> progress, CancellationToken cancellationToken)
	{
		return _manager.Value!.DownloadUpdatesAsync(_found!, progress, cancelToken: cancellationToken);
	}

	private static Release ToRelease(VelopackAsset asset)
	{
		return ReleaseNotes.Parse(asset.NotesMarkdown) with { Version = asset.Version.ToString(), Size = asset.Size };
	}
}
