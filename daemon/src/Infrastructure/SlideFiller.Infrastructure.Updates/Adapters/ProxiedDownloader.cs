/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Updates
 * File: ProxiedDownloader.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Application.Settings.Ports;
using Velopack.Sources;

namespace SlideFiller.Infrastructure.Updates.Adapters;

/// <summary>Sends every request through the proxy the settings name at that moment.</summary>
internal sealed class ProxiedDownloader(ISettingProvider settings) : HttpClientFileDownloader
{
	/// <inheritdoc />
	protected override HttpClientHandler CreateHttpClientHandler()
	{
		var handler = base.CreateHttpClientHandler();
		var proxy = settings.Current.Network.Proxy;
		handler.UseProxy = proxy.UseProxy;
		handler.Proxy = proxy.GetWebProxy();
		return handler;
	}
}
