/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller
 * File: Registration.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Application.Workflows.Services;

namespace SlideFiller.Server;

/// <summary>Registers the daemon.</summary>
internal static class Registration
{
	/// <summary>
	///     Adds Mediator with every handler of the referenced Application modules, the event publisher that broadcasts to
	///     clients, and the <see cref="DaemonServer" />. The module infrastructure is the caller's to add.
	/// </summary>
	/// <param name="services">The services.</param>
	/// <param name="options">The listening options; the current user's pipe by default.</param>
	/// <param name="log">The daemon's own log of this run; none by default.</param>
	public static IServiceCollection AddDaemon(this IServiceCollection services, DaemonOptions? options = null,
		DaemonLog? log = null)
	{
		services.AddLogging();
		services.TryAddSingleton(TimeProvider.System);
		services.AddMediator(mediator =>
		{
			mediator.ServiceLifetime = ServiceLifetime.Singleton;
			mediator.GenerateTypesAsInternal = true;
			mediator.NotificationPublisherType = typeof(BroadcastPublisher);
		});
		services.AddSingleton(provider => new Lazy<IPublisher>(provider.GetRequiredService<IPublisher>));
		services.AddSingleton<IEventPublisher, EventPublisher>();
		services.AddSingleton(options ?? new DaemonOptions());
		services.AddSingleton(log ?? new DaemonLog(""));
		services.AddSingleton<ClientSessions>();
		services.AddSingleton<ShutdownSignal>();
		services.AddSingleton(provider => new DaemonServer(provider.GetRequiredService<DaemonOptions>(),
			provider.GetRequiredService<ISender>(), provider.GetRequiredService<ClientSessions>(),
			provider.GetRequiredService<ILogger<DaemonServer>>()));
		return services;
	}
}