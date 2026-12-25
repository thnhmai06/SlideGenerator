/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: NetworkWatch.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.Logging;
using SlideFiller.Application.Cloud.Ports;
using SlideFiller.Application.Generation.Logic;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Application.Settings.Ports;

namespace SlideFiller.Application.Generation.Services;

/// <summary>
///     Tells a link that is broken from a network that is gone, and waits for the network. One per run, so its worksheets
///     share one wait.
/// </summary>
/// <remarks>
///     The network is gone when a link gives no answer at all and neither does any other server: the last ones that gave a
///     picture, those of the rows ahead, and one that is always there. Any answer counts, also a refusal. What the operating
///     system says about the network is not asked, because it is often wrong with a proxy or a VPN.
/// </remarks>
internal sealed class NetworkWatch(
	ICloudClient cloudClient,
	IHttpClientFactory clients,
	ISettingProvider settings,
	ILog log)
{
	private const int Remembered = 3;
	private static readonly Uri AlwaysThere = new("https://github.com/");

	private readonly List<Uri> _ahead = [];
	private readonly List<Uri> _answered = [];
	private readonly Lock _lock = new();
	private TaskCompletionSource _back = Signal();
	private Task<bool>? _check;
	private TaskCompletionSource _lost = Signal();
	private int _outages;

	/// <summary>Completes when the network is gone; it already has while a wait is under way.</summary>
	public Task Lost
	{
		get
		{
			lock (_lock) return _lost.Task;
		}
	}

	/// <summary>Completes when the network that was lost is back.</summary>
	public Task Back
	{
		get
		{
			lock (_lock) return _back.Task;
		}
	}

	/// <summary>How often the network was lost and came back.</summary>
	public int Outages
	{
		get
		{
			lock (_lock) return _outages;
		}
	}

	/// <summary>Remembers a server that gave a picture.</summary>
	/// <param name="address">Where the picture was.</param>
	public void Answered(Uri address)
	{
		Remember(_answered, address);
	}

	/// <summary>Remembers the server of a link that a row ahead needs.</summary>
	/// <param name="link">The link.</param>
	public void Expect(Uri link)
	{
		Remember(_ahead, link);
	}

	/// <summary>Finds out whether the network is gone, and if so waits until it is back.</summary>
	/// <param name="link">The link that gave no answer, as written in its cell.</param>
	/// <param name="outages">The <see cref="Outages" /> before the link was tried.</param>
	/// <param name="stopped">Ends the wait of everyone, when the run has no worksheet at work any more.</param>
	/// <returns><see langword="false" /> when the network was there all the time, so the link is at fault.</returns>
	public Task<bool> WaitAsync(Uri link, int outages, CancellationToken stopped)
	{
		lock (_lock)
		{
			// The network was gone during the try, so its failure says nothing about the link.
			if (_outages != outages) return Task.FromResult(true);

			if (_check is not { IsCompleted: false }) _check = Task.Run(() => CheckAsync(link, stopped), stopped);
			return _check;
		}
	}

	private async Task<bool> CheckAsync(Uri link, CancellationToken stopped)
	{
		if (await IsThereAsync(link, stopped).ConfigureAwait(false)) return false;

		log.Write(LogLevel.Information, new NetworkLost());
		lock (_lock)
		{
			_back = Signal();
			_lost.SetResult();
		}

		var delay = 1d;
		do
		{
			// The delays of the settings, read again each time, but never none.
			var most = Math.Max(1, settings.Current.Network.Retry.MaxRetryDelay);
			await Task.Delay(TimeSpan.FromSeconds(Math.Min(delay, most)), stopped).ConfigureAwait(false);
			delay = Math.Min(delay * 2, most);
		} while (!await IsThereAsync(link, stopped).ConfigureAwait(false));

		log.Write(LogLevel.Information, new NetworkBack());
		lock (_lock)
		{
			_outages++;
			_lost = Signal();
			_back.SetResult();
		}

		return true;
	}

	// Asks all of them at once, and is content with the first answer.
	private async Task<bool> IsThereAsync(Uri link, CancellationToken stopped)
	{
		Uri[] servers;
		lock (_lock)
		{
			servers = [.. _answered.Concat(_ahead).Append(AlwaysThere).Distinct().Where(server => server != Root(link))];
		}

		using var enough = CancellationTokenSource.CreateLinkedTokenSource(stopped);
		using var client = clients.CreateHttpClientWithSetting(settings);
		using var prober = clients.CreateHttpClientWithSetting(settings, HttpClients.Probe);
		List<Task<bool>> asked =
			[AnswersAsync(link, client, enough.Token), .. servers.Select(server => IsUpAsync(server, prober, enough.Token))];
		while (asked.Count > 0)
		{
			var first = await Task.WhenAny(asked).ConfigureAwait(false);
			if (await first.ConfigureAwait(false))
			{
				await enough.CancelAsync().ConfigureAwait(false);
				return true;
			}

			asked.Remove(first);
		}

		stopped.ThrowIfCancellationRequested();
		return false;
	}

	// The link itself is asked in the way a picture is looked up, so what it says is what a new try would get.
	private async Task<bool> AnswersAsync(Uri link, HttpClient client, CancellationToken ct)
	{
		try
		{
			await cloudClient.InspectAsync(link, client, ct).ConfigureAwait(false);
			return true;
		}
		catch (Exception ex)
		{
			return ex is HttpRequestException { StatusCode: not null };
		}
	}

	private static async Task<bool> IsUpAsync(Uri server, HttpClient client, CancellationToken ct)
	{
		try
		{
			using var request = new HttpRequestMessage(HttpMethod.Head, server);
			using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
				.ConfigureAwait(false);
			return true;
		}
		catch
		{
			return false;
		}
	}

	private void Remember(List<Uri> servers, Uri address)
	{
		var server = Root(address);
		lock (_lock)
		{
			servers.Remove(server);
			servers.Add(server);
			if (servers.Count > Remembered) servers.RemoveAt(0);
		}
	}

	private static Uri Root(Uri address)
	{
		return new Uri(address, "/");
	}

	private static TaskCompletionSource Signal()
	{
		return new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
	}
}
