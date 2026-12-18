/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller
 * File: DaemonServer.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.IO.Pipes;
using Mediator;
using Microsoft.Extensions.Logging;

namespace SlideFiller.Server;

/// <summary>Accepts clients on the pipe and serves each one on its own session.</summary>
internal sealed class DaemonServer
{
	private readonly ILogger<DaemonServer> _logger;
	private readonly DaemonOptions _options;
	private readonly ISender _sender;
	private readonly ClientSessions _sessions;

	internal DaemonServer(DaemonOptions options, ISender sender, ClientSessions sessions, ILogger<DaemonServer> logger)
	{
		_options = options;
		_sender = sender;
		_sessions = sessions;
		_logger = logger;
	}

	/// <summary>How many clients are connected.</summary>
	public int ClientCount => _sessions.Count;

	/// <summary>Accepts clients until <paramref name="ct" /> is cancelled, then disconnects them all.</summary>
	/// <param name="ct">Stops the server.</param>
	public async Task RunAsync(CancellationToken ct)
	{
		var ready = false;
		try
		{
			while (!ct.IsCancellationRequested)
			{
				var pipe = new NamedPipeServerStream(_options.PipeName, PipeDirection.InOut,
					NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte,
					PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
				if (!ready)
				{
					_logger.LogInformation("Ready on pipe {Pipe}.", _options.PipeName);
					ready = true;
				}

				try
				{
					await pipe.WaitForConnectionAsync(ct).ConfigureAwait(false);
				}
				catch (IOException exception)
				{
					// Windows reports a client that left before it was accepted this way; the others must still be served.
					await pipe.DisposeAsync().ConfigureAwait(false);
					_logger.LogDebug(exception, "A client left before it was accepted.");
					continue;
				}
				catch
				{
					await pipe.DisposeAsync().ConfigureAwait(false);
					throw;
				}

				Serve(pipe);
			}
		}
		catch (OperationCanceledException) when (ct.IsCancellationRequested)
		{
		}
		finally
		{
			await Task.WhenAll(_sessions.All.Select(session => session.DisposeAsync().AsTask())).ConfigureAwait(false);
		}
	}

	private void Serve(Stream pipe)
	{
		var session = new ClientSession(pipe, _sender, _options.ChannelCapacity, _logger);
		_sessions.Add(session);
		session.Start();
		_logger.LogInformation("A client connected ({Count} connected).", _sessions.Count);
		_ = session.Completion.ContinueWith(async _ =>
		{
			_sessions.Remove(session);
			await session.DisposeAsync().ConfigureAwait(false);
			_logger.LogInformation("A client disconnected ({Count} connected).", _sessions.Count);
		}, TaskScheduler.Default);
	}
}