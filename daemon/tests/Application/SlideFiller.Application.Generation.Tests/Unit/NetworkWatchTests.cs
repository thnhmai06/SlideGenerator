/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation.Tests
 * File: NetworkWatchTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Collections.Concurrent;
using System.Net;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using NSubstitute;
using SlideFiller.Application.Cloud.Ports;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Generation.Services;
using SlideFiller.Application.Images.Ports;
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Application.Settings.Ports;
using SlideFiller.Domain.Cloud;
using SlideFiller.Domain.Generation.Pictures;
using SlideFiller.Domain.Images;
using SlideFiller.Domain.Settings;
using SlideFiller.Infrastructure.Storage.Services;
using Xunit;

namespace SlideFiller.Application.Generation.Tests.Unit;

/// <summary>
///     Tests of <see cref="NetworkWatch" /> through <see cref="ImageCache" />, on a network that can be switched off.
/// </summary>
public sealed class NetworkWatchTests : IDisposable
{
	private static readonly Uri Link = new("https://a.example/pictures/an.png");
	private static readonly Uri Other = new("https://b.example/binh.png");

	private readonly ImageCache _cache;
	private readonly string _folder = Directory.CreateTempSubdirectory("slidefiller-network-").FullName;
	private readonly ILog _log = Substitute.For<ILog>();
	private readonly FakeNetwork _network = new();

	/// <summary>One try for each link, and the shortest wait there is.</summary>
	public NetworkWatchTests()
	{
		var settings = Substitute.For<ISettingProvider>();
		settings.Current.Returns(new Setting
		{
			Network = new Setting.NetworkSetting
				{ Retry = new Setting.RetrySetting { MaxRetries = 0, MaxRetryDelay = 0, Timeout = 30 } }
		});
		var loader = Substitute.For<IImageLoader>();
		loader.TryGetMetadata(Arg.Any<string>(), out Arg.Any<ImageMetadata>()).Returns(true);
		_cache = new ImageCache(new LocalFileStore(), _folder, _network, loader, _network, settings, _log);
	}

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	/// <inheritdoc />
	public void Dispose()
	{
		_cache.Dispose();
		Directory.Delete(_folder, true);
	}

	/// <summary>A link that gives no answer while another server does is at fault, and the next row asks it again.</summary>
	[Fact]
	public async Task FetchAsync_OnlyTheLinkIsSilent_IsUnreachableAndAskedAgainNextTime()
	{
		_network.Silent.TryAdd(Link.Host, true);

		var first = await _cache.FetchAsync(Link, null, Ct);
		_network.Silent.TryRemove(Link.Host, out _);
		var second = await _cache.FetchAsync(Link, null, Ct);

		first.Problem.Should().Be(new PictureProblem.LinkUnreachable(null, Link.OriginalString));
		second.Value.Should().NotBeNull();
		_log.DidNotReceive().Write(LogLevel.Information, Arg.Any<NetworkLost>());
	}

	/// <summary>While the network is gone every caller waits, together, and then gets its picture.</summary>
	[Fact]
	public async Task FetchAsync_NetworkIsGone_WaitsOnceForAllAndGoesOn()
	{
		_network.IsGone = true;
		var (first, firstWaits, firstTold) = Fetch(Link);
		var (second, secondWaits, secondTold) = Fetch(Other);
		await Task.WhenAll(firstWaits, secondWaits).WaitAsync(Ct);
		// Told to wait is one thing; both links must have been refused themselves.
		while (_network.Refused.Distinct().Count(host => host == Link.Host || host == Other.Host) < 2)
			await Task.Delay(20, Ct);
		first.IsCompleted.Should().BeFalse();

		_network.IsGone = false;

		(await first).Value.Should().NotBeNull();
		(await second).Value.Should().NotBeNull();
		firstTold.Should().Equal(true, false);
		secondTold.Should().Equal(true, false);
		_log.Received(1).Write(LogLevel.Information, Arg.Any<NetworkLost>());
		_log.Received(1).Write(LogLevel.Information, Arg.Any<NetworkBack>());
	}

	/// <summary>A try that began before the network was lost and fails after it is back is no proof against its link.</summary>
	[Fact]
	public async Task FetchAsync_TryOutlastsTheOutage_IsTriedAgain()
	{
		_network.Hangs = Other.Host;
		var late = _cache.FetchAsync(Other, null, Ct);
		await _network.Hanging.Task.WaitAsync(Ct);
		_network.IsGone = true;
		var (fetch, waits, _) = Fetch(Link);
		await waits.WaitAsync(Ct);
		_network.IsGone = false;
		await fetch;

		_network.BreaksOff.SetResult();

		(await late).Value.Should().NotBeNull();
	}

	/// <summary>A link that stays silent once the network is back is given up like any broken one.</summary>
	[Fact]
	public async Task FetchAsync_LinkStaysSilentAfterTheNetworkIsBack_IsUnreachable()
	{
		_network.IsGone = true;
		_network.Silent.TryAdd(Link.Host, true);
		var (fetch, waits, _) = Fetch(Link);
		await waits.WaitAsync(Ct);

		_network.IsGone = false;

		(await fetch).Problem.Should().Be(new PictureProblem.LinkUnreachable(null, Link.OriginalString));
	}

	/// <summary>A download that breaks off because the network goes away is done again when it is back.</summary>
	[Fact]
	public async Task FetchAsync_NetworkGoesAwayDuringADownload_DownloadsAgain()
	{
		_network.GoesAwayOnDownload = true;
		var (fetch, waits, _) = Fetch(Link);
		await waits.WaitAsync(Ct);

		_network.IsGone = false;

		(await fetch).Value.Should().NotBeNull();
	}

	/// <summary>A pause ends the wait of its worksheet at once and leaves the others waiting.</summary>
	[Fact]
	public async Task FetchAsync_CancelledWhileWaiting_LeavesAtOnceAndAlone()
	{
		_network.IsGone = true;
		using var pause = new CancellationTokenSource();
		var (paused, pausedWaits, _) = Fetch(Link, pause.Token);
		var (other, otherWaits, _) = Fetch(Link);
		await Task.WhenAll(pausedWaits, otherWaits).WaitAsync(Ct);

		await pause.CancelAsync();

		await FluentActions.Awaiting(() => paused).Should().ThrowAsync<OperationCanceledException>();
		other.IsCompleted.Should().BeFalse();
		_network.IsGone = false;
		(await other).Value.Should().NotBeNull();
	}

	/// <summary>
	///     Only the link itself is asked at its full address. Of the server of an earlier picture and of a row ahead only the
	///     root page is asked for.
	/// </summary>
	[Fact]
	public async Task FetchAsync_NetworkIsGone_AsksTheRootPagesOfTheOtherServers()
	{
		await _cache.FetchAsync(Other, null, Ct);
		_network.IsGone = true;
		var (fetch, waits, _) = Fetch(Link);
		// Only once the wait for the first link is under way, so that is the one asked in full.
		await waits.WaitAsync(Ct);
		_cache.Prefetch(new Uri("https://c.example/chi.png?token=1"));
		while (!_network.Probed.Contains("HEAD https://c.example/")) await Task.Delay(20, Ct);
		_network.IsGone = false;
		await fetch;

		_network.Probed.Distinct().Should().BeEquivalentTo(
			"HEAD https://b.example/", "HEAD https://c.example/", "HEAD https://github.com/");
	}

	private (Task<Shared.Result<string>> Fetch, Task Waits, List<bool> Told) Fetch(Uri link, CancellationToken? ct = null)
	{
		var waits = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var told = new List<bool>();
		var fetch = _cache.FetchAsync(link, null, ct ?? Ct, isWaiting =>
		{
			told.Add(isWaiting);
			if (isWaiting) waits.TrySetResult();
		});
		return (fetch, waits.Task, told);
	}

	/// <summary>Every server answers, unless it is silent or the network is gone.</summary>
	private sealed class FakeNetwork : HttpMessageHandler, ICloudClient, IHttpClientFactory
	{
		private volatile bool _isGone;

		public bool IsGone
		{
			get => _isGone;
			set => _isGone = value;
		}

		public bool GoesAwayOnDownload { get; set; }

		public ConcurrentDictionary<string, bool> Silent { get; } = new();

		public ConcurrentBag<string> Probed { get; } = [];

		public ConcurrentBag<string> Refused { get; } = [];

		/// <summary>The host whose next request gives nothing until <see cref="BreaksOff" />.</summary>
		public string? Hangs { get; set; }

		public TaskCompletionSource Hanging { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public TaskCompletionSource BreaksOff { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public async Task<ContentInformation> InspectAsync(Uri uri, HttpClient? httpClient = null,
			CancellationToken cancellationToken = default)
		{
			if (uri.Host == Hangs)
			{
				Hangs = null;
				Hanging.SetResult();
				await BreaksOff.Task.WaitAsync(cancellationToken);
				throw new HttpRequestException("Broken off.");
			}

			Ask(uri);
			return new ContentInformation(uri, "image/png", 1);
		}

		public Task DownloadToFileAsync(Uri uri, string savePath, long maxBytes, HttpClient? httpClient = null,
			CancellationToken cancellationToken = default, Func<uint>? bytesPerSecond = null)
		{
			if (GoesAwayOnDownload)
			{
				GoesAwayOnDownload = false;
				IsGone = true;
			}

			Ask(uri);
			return File.WriteAllBytesAsync(savePath, [1], cancellationToken);
		}

		public HttpClient CreateClient(string name)
		{
			return new HttpClient(this, false);
		}

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
		{
			Probed.Add($"{request.Method} {request.RequestUri}");
			Ask(request.RequestUri!);
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
		}

		private void Ask(Uri uri)
		{
			if (!IsGone && !Silent.ContainsKey(uri.Host)) return;

			Refused.Add(uri.Host);
			throw new HttpRequestException("No answer.");
		}
	}
}
