/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Updates.Tests
 * File: UpdaterTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using SlideFiller.Application.Settings.Messages;
using SlideFiller.Application.Settings.Ports;
using SlideFiller.Application.Updates.Handlers;
using SlideFiller.Application.Updates.Messages;
using SlideFiller.Application.Updates.Ports;
using SlideFiller.Application.Updates.Services;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Domain.Settings;
using SlideFiller.Domain.Updates;
using Xunit;

namespace SlideFiller.Application.Updates.Tests;

/// <summary>The state of the update as checks and downloads go by.</summary>
public sealed class UpdaterTests
{
	private static readonly Release Next = new() { Version = "2.1.0", Size = 1000 };
	private static readonly Release Later = new() { Version = "2.2.0", Size = 2000 };

	private readonly FakeSource _source = new();
	private readonly Clock _clock = new();
	private readonly List<UpdateState> _published = [];
	private readonly ISettingProvider _settings = Substitute.For<ISettingProvider>();

	/// <summary>Records what is published; automatic updates are on by default.</summary>
	public UpdaterTests()
	{
		Automatic(true);
	}

	private void Automatic(bool on)
	{
		_settings.Current.Returns(new Setting { Update = new Setting.UpdateSetting { AutoUpdate = on } });
	}

	private Updater Create()
	{
		var events = Substitute.For<IEventPublisher>();
		events.When(e => e.Publish(Arg.Any<Event>()))
			.Do(call => _published.Add(((UpdateChanged)call.Arg<Event>()).Update));
		return new Updater(_source, _settings, events, _clock, NullLogger<Updater>.Instance);
	}

	/// <summary>A copy that was not packaged never leaves Idle.</summary>
	[Fact]
	public async Task CheckAndDownload_NotPackaged_StaysIdle()
	{
		_source.IsPackaged = false;
		_source.Waiting = Next;
		var updater = Create();

		await updater.CheckAsync();
		await updater.DownloadAsync();
		await updater.RunAsync(TestContext.Current.CancellationToken);

		updater.State.Should().Be(new UpdateState());
		_published.Should().BeEmpty();
		_source.Checks.Should().Be(0);
	}

	/// <summary>A check is shown while it runs and asking again starts no second one.</summary>
	[Fact]
	public async Task CheckAsync_WhileChecking_DoesNothing()
	{
		var answer = new TaskCompletionSource<Release?>();
		_source.Check = () => answer.Task;
		var updater = Create();

		var first = updater.CheckAsync();
		var second = updater.CheckAsync();
		var download = updater.DownloadAsync();
		updater.State.Status.Should().Be(UpdateStatus.Checking);
		answer.SetResult(null);
		await Task.WhenAll(first, second, download);

		_source.Checks.Should().Be(1);
		updater.State.Should().Be(new UpdateState(UpdateStatus.UpToDate, _clock.GetUtcNow()));
		_published.Select(s => s.Status).Should().Equal(UpdateStatus.Checking, UpdateStatus.UpToDate);
	}

	/// <summary>A download with nothing available does nothing.</summary>
	[Fact]
	public async Task DownloadAsync_NothingAvailable_DoesNothing()
	{
		var updater = Create();

		await updater.DownloadAsync();

		_published.Should().BeEmpty();
	}

	/// <summary>Progress is published once per whole percent and ends with a restart being needed.</summary>
	[Fact]
	public async Task DownloadAsync_Available_PublishesEachPercentOnce()
	{
		_source.Check = () => Task.FromResult<Release?>(Next);
		_source.Download = percent =>
		{
			foreach (var value in new[] { 0, 10, 10, 5, 55, 100 }) percent(value);
			return Task.CompletedTask;
		};
		var updater = Create();
		await updater.CheckAsync();
		updater.State.Status.Should().Be(UpdateStatus.Available);
		_published.Clear();

		await updater.DownloadAsync();

		_published.Select(s => (s.Status, s.Downloaded)).Should().Equal(
			(UpdateStatus.Downloading, 0L), (UpdateStatus.Downloading, 100L), (UpdateStatus.Downloading, 550L),
			(UpdateStatus.Downloading, 1000L), (UpdateStatus.RestartRequired, 1000L));
	}

	/// <summary>A failed check says why, and the next one starts over.</summary>
	[Fact]
	public async Task CheckAsync_Fails_ThenStartsOver()
	{
		_source.Check = () => Task.FromException<Release?>(new HttpRequestException("offline"));
		var updater = Create();

		await updater.CheckAsync();
		updater.State.Status.Should().Be(UpdateStatus.Failed);
		updater.State.Error.Should().Be(new UpdateProblem.CheckFailed("offline"));
		await updater.DownloadAsync();
		updater.State.Status.Should().Be(UpdateStatus.Failed);

		_source.Check = () => Task.FromResult<Release?>(Next);
		await updater.CheckAsync();
		updater.State.Should().Be(new UpdateState(UpdateStatus.Available, _clock.GetUtcNow(), Next));
	}

	/// <summary>A failed download keeps the release and can be asked for again.</summary>
	[Fact]
	public async Task DownloadAsync_Fails_CanBeAskedAgain()
	{
		_source.Check = () => Task.FromResult<Release?>(Next);
		_source.Download = _ => Task.FromException(new IOException("disk full"));
		var updater = Create();
		await updater.CheckAsync();

		await updater.DownloadAsync();
		updater.State.Status.Should().Be(UpdateStatus.Failed);
		updater.State.Release.Should().Be(Next);
		updater.State.Error.Should().Be(new UpdateProblem.DownloadFailed("disk full"));

		_source.Download = _ => Task.CompletedTask;
		await updater.DownloadAsync();
		updater.State.Status.Should().Be(UpdateStatus.RestartRequired);
		updater.State.Error.Should().BeNull();
	}

	/// <summary>An update downloaded earlier is kept by checks that find nothing newer or fail.</summary>
	[Fact]
	public async Task CheckAsync_UpdateWaiting_IsNotLost()
	{
		_source.Waiting = Next;
		var updater = Create();
		updater.State.Should().Be(new UpdateState(UpdateStatus.RestartRequired, Release: Next, Downloaded: 1000));

		foreach (var found in new[] { null, Next })
		{
			_source.Check = () => Task.FromResult(found);
			await updater.CheckAsync();
			updater.State.Status.Should().Be(UpdateStatus.RestartRequired);
			updater.State.Release.Should().Be(Next);
		}

		_source.Check = () => Task.FromException<Release?>(new HttpRequestException("offline"));
		await updater.CheckAsync();
		updater.State.Status.Should().Be(UpdateStatus.RestartRequired);
		updater.State.Error.Should().Be(new UpdateProblem.CheckFailed("offline"));

		_source.Check = () => Task.FromResult<Release?>(Later);
		await updater.CheckAsync();
		updater.State.Should().Be(new UpdateState(UpdateStatus.Available, _clock.GetUtcNow(), Later));
	}

	/// <summary>With automatic updates on, it checks and downloads at start and every six hours.</summary>
	[Fact]
	public async Task RunAsync_Automatic_ChecksAtStartAndEverySixHours()
	{
		_source.Check = () => Task.FromResult<Release?>(Next);
		var updater = Create();
		using var stop = new CancellationTokenSource();

		var running = updater.RunAsync(stop.Token);
		await _clock.Waiting();
		updater.State.Status.Should().Be(UpdateStatus.RestartRequired);
		_source.Checks.Should().Be(1);

		_clock.Advance(TimeSpan.FromHours(6));
		await _clock.Waiting();
		_source.Checks.Should().Be(2);

		await stop.CancelAsync();
		await running;
	}

	/// <summary>Waking makes it look at the setting again; an unrelated change checks nothing.</summary>
	[Fact]
	public async Task RunAsync_SettingsChanged_FollowsTheSetting()
	{
		Automatic(false);
		var updater = Create();
		var handler = new WakeUpdaterHandler(updater);
		using var stop = new CancellationTokenSource();

		var running = updater.RunAsync(stop.Token);
		_source.Checks.Should().Be(0);

		Automatic(true);
		await handler.Handle(new SettingsChanged(_settings.Current), CancellationToken.None);
		await _clock.Waiting();
		_source.Checks.Should().Be(1);

		await handler.Handle(new SettingsChanged(_settings.Current), CancellationToken.None);
		await _clock.Waiting();
		_source.Checks.Should().Be(1);

		await stop.CancelAsync();
		await running;
	}

	/// <summary>Stopping ends a download that is still going on.</summary>
	[Fact]
	public async Task RunAsync_Stopped_CancelsTheDownload()
	{
		_source.Check = () => Task.FromResult<Release?>(Next);
		var started = new TaskCompletionSource();
		_source.DownloadUntil = async ct =>
		{
			started.SetResult();
			await Task.Delay(Timeout.Infinite, ct);
		};
		var updater = Create();
		using var stop = new CancellationTokenSource();

		var running = updater.RunAsync(stop.Token);
		await started.Task;
		await stop.CancelAsync();
		await running;

		updater.State.Error.Should().BeNull();
	}

	/// <summary>A clock that tells when a timer starts waiting on it.</summary>
	private sealed class Clock : FakeTimeProvider
	{
		private readonly SemaphoreSlim _timers = new(0);

		public Task Waiting()
		{
			return _timers.WaitAsync(TestContext.Current.CancellationToken);
		}

		public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
		{
			var timer = base.CreateTimer(callback, state, dueTime, period);
			_timers.Release();
			return timer;
		}
	}

	private sealed class FakeSource : IUpdateSource
	{
		public Func<Task<Release?>> Check { get; set; } = () => Task.FromResult<Release?>(null);
		public Func<Action<int>, Task> Download { get; set; } = _ => Task.CompletedTask;
		public Func<CancellationToken, Task>? DownloadUntil { get; set; }
		public int Checks { get; private set; }
		public bool IsPackaged { get; set; } = true;
		public Release? Waiting { get; set; }

		public Task<Release?> CheckAsync(CancellationToken cancellationToken)
		{
			Checks++;
			return Check();
		}

		public Task DownloadAsync(Action<int> progress, CancellationToken cancellationToken)
		{
			return DownloadUntil?.Invoke(cancellationToken) ?? Download(progress);
		}
	}
}
