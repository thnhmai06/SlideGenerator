/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: DownloadClient.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Application.Settings.Ports;

namespace SlideFiller.Application.Generation.Logic;

/// <summary>
///     Names of the named <see cref="System.Net.Http.HttpClient" /> instances the application asks for.
/// </summary>
public static class HttpClients
{
	/// <summary>The client that downloads images; its handler carries the proxy setting.</summary>
	public const string Download = "SlideFiller";

	/// <summary>The client that asks whether a server is there; it is content with a redirect.</summary>
	public const string Probe = "SlideFiller.Probe";
}

/// <summary>Creates the HTTP clients that download images.</summary>
internal static class DownloadClient
{
	/// <summary>
	///     Creates a fresh <see cref="HttpClient" /> from <paramref name="httpClientFactory" /> (cheap — the
	///     underlying <see cref="HttpMessageHandler" /> is pooled/reused by the factory) configured with the
	///     current <c>Network</c> setting's timeout. Proxy is applied on the pooled handler itself (see
	///     <c>AddHttpClient</c> registration in <c>Registration.cs</c>), refreshed whenever the factory
	///     recycles the handler. Call this at the point of use instead of caching one client for reuse.
	/// </summary>
	internal static HttpClient CreateHttpClientWithSetting(this IHttpClientFactory httpClientFactory,
		ISettingProvider settingProvider, string name = HttpClients.Download)
	{
		var client = httpClientFactory.CreateClient(name);
		client.Timeout = TimeSpan.FromSeconds(settingProvider.Current.Network.Retry.Timeout);
		return client;
	}
}