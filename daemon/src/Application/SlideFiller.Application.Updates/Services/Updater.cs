/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Updates
 * File: Updater.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.Logging;
using SlideFiller.Application.Settings.Ports;
using SlideFiller.Application.Updates.Messages;
using SlideFiller.Application.Updates.Ports;
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Domain.Updates;

namespace SlideFiller.Application.Updates.Services;

/// <summary>Looks for releases of the app and downloads them; it never applies one.</summary>
public sealed class Updater
{
	private static readonly TimeSpan Interval = TimeSpan.FromHours(6);

	private readonly TimeProvider _clock;
	private readonly IEventPublisher _events;
	private readonly Lock _lock = new();
	private readonly ILogger<Updater> _logger;
	private readonly ISettingProvider _settings;
	private readonly IUpdateSource _source;
	private readonly CancellationTokenSource _stopping = new();
	private UpdateState _state = new();
	private TaskCompletionSource _wake = new(TaskCreationOptions.RunContinuationsAsynchronously);
	private Task _work = Task.CompletedTask;

	/// <summary>Starts from the release already waiting, if there is one.</summary>
	/// <param name="source">Where the releases come from.</param>
	/// <param name="settings">Says whether to update without being asked.</param>
	/// <param name="events">Receives every change of the state.</param>
	/// <param name="clock">Stamps the checks and spaces the automatic ones.</param>
	/// <param name="logger">Records failures.</param>
	public Updater(IUpdateSource source, ISettingProvider settings, IEventPublisher events, TimeProvider clock,
		ILogger<Updater> logger)
	{
		_source = source;
		_settings = settings;
		_events = events;
		_clock = clock;
		_logger = logger;
		if (source.IsPackaged && source.Waiting is { } waiting)
			_state = new UpdateState(UpdateStatus.RestartRequired, Release: waiting, Downloaded: waiting.Size);
	}

	/// <summary>The state now.</summary>
	public UpdateState State
	{
		get
		{
			lock (_lock)
			{
				return _state;
			}
		}
	}

	private bool IsBusy => _state.Status is UpdateStatus.Checking or UpdateStatus.Downloading;

	/// <summary>Looks for a release, unless a check or a download already goes on.</summary>
	/// <returns>The work going on; it never fails.</returns>
	public Task CheckAsync()
	{
		if (!_source.IsPackaged) return Task.CompletedTask;

		lock (_lock)
		{
			if (IsBusy) return _work;
			Change(_state with { Status = UpdateStatus.Checking, Error = null });
			return _work = Task.Run(RunCheckAsync);
		}
	}

	/// <summary>Downloads the release found, if there is one to download.</summary>
	/// <returns>The work going on; it never fails.</returns>
	public Task DownloadAsync()
	{
		lock (_lock)
		{
			if (IsBusy) return _work;
			var available = _state.Status == UpdateStatus.Available ||
			                _state.Error is UpdateProblem.DownloadFailed;
			if (!available || _state.Release is not { } release) return Task.CompletedTask;

			Change(_state with { Status = UpdateStatus.Downloading, Downloaded = 0, Error = null });
			return _work = Task.Run(() => RunDownloadAsync(release));
		}
	}

	/// <summary>Makes <see cref="RunAsync" /> look at the setting again at once.</summary>
	public void Wake()
	{
		lock (_lock)
		{
			_wake.TrySetResult();
		}
	}

	/// <summary>
	///     While automatic updates are on and this copy can be updated, checks now and every six hours and downloads what is found. Cancelling
	///     also ends the work going on.
	/// </summary>
	/// <param name="cancellationToken">Stops the updater for good.</param>
	public async Task RunAsync(CancellationToken cancellationToken)
	{
		if (!_source.IsPackaged) return;

		await using var registration = cancellationToken.Register(_stopping.Cancel);
		try
		{
			while (!cancellationToken.IsCancellationRequested)
			{
				var automatic = _settings.Current.Update.AutoUpdate;
				if (automatic)
				{
					await CheckAsync().ConfigureAwait(false);
					await DownloadAsync().ConfigureAwait(false);
				}

				await WaitAsync(automatic, cancellationToken).ConfigureAwait(false);
			}
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
		}

		Task work;
		lock (_lock)
		{
			work = _work;
		}

		await work.ConfigureAwait(false);
	}

	// Returns when the setting is no longer what it was, or when the next automatic check is due.
	private async Task WaitAsync(bool automatic, CancellationToken cancellationToken)
	{
		var since = _clock.GetTimestamp();
		while (true)
		{
			Task wake;
			lock (_lock)
			{
				if (_wake.Task.IsCompleted)
					_wake = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
				wake = _wake.Task;
			}

			if (_settings.Current.Update.AutoUpdate != automatic) return;

			var left = automatic ? Interval - _clock.GetElapsedTime(since) : Timeout.InfiniteTimeSpan;
			if (automatic && left <= TimeSpan.Zero) return;

			try
			{
				await wake.WaitAsync(left, _clock, cancellationToken).ConfigureAwait(false);
			}
			catch (TimeoutException)
			{
				return;
			}
		}
	}

	private async Task RunCheckAsync()
	{
		try
		{
			var found = await _source.CheckAsync(_stopping.Token).ConfigureAwait(false);
			var waiting = _source.Waiting;
			var now = _clock.GetUtcNow();
			lock (_lock)
			{
				if (found is not null && found.Version != waiting?.Version)
					Change(new UpdateState(UpdateStatus.Available, now, found));
				else if (waiting is not null)
					Change(new UpdateState(UpdateStatus.RestartRequired, now, waiting, waiting.Size));
				else
					Change(new UpdateState(UpdateStatus.UpToDate, now));
			}
		}
		catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
		{
		}
		catch (Exception exception)
		{
			_logger.LogWarning(exception, "Checking for updates failed.");
			var waiting = _source.Waiting;
			var problem = new UpdateProblem.CheckFailed(exception.Message);
			lock (_lock)
			{
				Change(waiting is null
					? new UpdateState(UpdateStatus.Failed, _clock.GetUtcNow(), Error: problem)
					: new UpdateState(UpdateStatus.RestartRequired, _clock.GetUtcNow(), waiting, waiting.Size,
						problem));
			}
		}
	}

	private async Task RunDownloadAsync(Release release)
	{
		var published = 0;
		try
		{
			await _source.DownloadAsync(percent =>
			{
				lock (_lock)
				{
					if (_state.Status != UpdateStatus.Downloading || percent <= published) return;
					published = percent;
					Change(_state with { Downloaded = release.Size * percent / 100 });
				}
			}, _stopping.Token).ConfigureAwait(false);
			lock (_lock)
			{
				Change(_state with { Status = UpdateStatus.RestartRequired, Downloaded = release.Size });
			}
		}
		catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
		{
		}
		catch (Exception exception)
		{
			_logger.LogWarning(exception, "Downloading the update failed.");
			lock (_lock)
			{
				Change(_state with
				{
					Status = UpdateStatus.Failed, Error = new UpdateProblem.DownloadFailed(exception.Message)
				});
			}
		}
	}

	// Called under the lock, so the events keep the order of the changes.
	private void Change(UpdateState state)
	{
		_state = state;
		_events.Publish(new UpdateChanged(state));
	}
}
