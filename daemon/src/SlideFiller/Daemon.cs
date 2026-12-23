/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller
 * File: Daemon.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SlideFiller.Application.Settings.Ports;
using SlideFiller.Application.Updates.Services;
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Application.Workflows.Services;
using SlideFiller.Domain.Workflows.Workflows;
using SlideFiller.Server;

namespace SlideFiller;

/// <summary>The life of the daemon: start, serve, stop.</summary>
internal static class Daemon
{
	/// <summary>
	///     Loads the settings, recovers the stored workflows, serves clients, and on <paramref name="stopRequested" />, a
	///     shutdown request or after
	///     <paramref name="idleTimeout" /> with no client and no running workflow, pauses the workflows and flushes the store.
	/// </summary>
	/// <param name="services">The composed container; the database is already migrated.</param>
	/// <param name="idleTimeout">How long to wait with nothing to do before stopping.</param>
	/// <param name="stopRequested">Asks the daemon to stop; so does a <c>ShutdownDaemon</c> request.</param>
	public static async Task RunAsync(IServiceProvider services, TimeSpan idleTimeout, CancellationToken stopRequested)
	{
		var shutdown = services.GetRequiredService<ShutdownSignal>().Token;
		using var stopped = CancellationTokenSource.CreateLinkedTokenSource(stopRequested, shutdown);
		var stop = stopped.Token;
		var log = services.GetRequiredService<DaemonLog>();
		var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(Daemon));
		log.Attach(services.GetRequiredService<IEventPublisher>());
		var runtime = services.GetRequiredService<Runtime>();
		var server = services.GetRequiredService<DaemonServer>();
		var time = services.GetRequiredService<TimeProvider>();

		await services.GetRequiredService<ISettingManager>().Load().ConfigureAwait(false);
		await runtime.RecoverAsync(stop).ConfigureAwait(false);

		using var stopServer = CancellationTokenSource.CreateLinkedTokenSource(stop);
		var serving = server.RunAsync(stopServer.Token);
		var updating = services.GetRequiredService<Updater>().RunAsync(stopServer.Token);
		var reason = "the server ended";
		try
		{
			var poll = TimeSpan.FromMilliseconds(Math.Clamp(idleTimeout.TotalMilliseconds / 5, 50, 5_000));
			using var timer = new PeriodicTimer(poll, time);
			var idleSince = time.GetTimestamp();
			while (await timer.WaitForNextTickAsync(stop).ConfigureAwait(false))
			{
				if (serving.IsCompleted) break;
				var busy = server.ClientCount > 0 ||
				           runtime.All.Any(workflow =>
					           workflow.Status is WorkflowStatus.Pending or WorkflowStatus.Running);
				if (busy)
				{
					idleSince = time.GetTimestamp();
				}
				else if (time.GetElapsedTime(idleSince) >= idleTimeout)
				{
					reason = $"no client and no running workflow for {idleTimeout}";
					break;
				}
			}
		}
		catch (OperationCanceledException) when (stop.IsCancellationRequested)
		{
			reason = shutdown.IsCancellationRequested ? "a client asked for it" : "a stop signal";
		}
		finally
		{
			logger.LogInformation("Stopping: {Reason}.", reason);
			await stopServer.CancelAsync().ConfigureAwait(false);
			try
			{
				await serving.ConfigureAwait(false);
			}
			finally
			{
				await runtime.ShutdownAsync().ConfigureAwait(false);
				await updating.ConfigureAwait(false);
				log.Detach();
			}
		}
	}
}