/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Recipes
 * File: Utilities.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Settings;
using SlideGenerator.Application.Settings.Ports;

namespace SlideGenerator.Application.Recipes.Logic;

/// <summary>
///     Names of the named <see cref="System.Net.Http.HttpClient" /> instances the application asks for.
/// </summary>
public static class HttpClients
{
	/// <summary>The client that downloads images; its handler carries the proxy setting.</summary>
	public const string Download = "SlideGenerator";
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
		ISettingProvider settingProvider)
	{
		var client = httpClientFactory.CreateClient(HttpClients.Download);
		client.Timeout = TimeSpan.FromSeconds(settingProvider.Current.Network.Retry.Timeout);
		return client;
	}
}
