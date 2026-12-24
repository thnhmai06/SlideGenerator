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
using Microsoft.Extensions.Logging;

namespace SlideFiller.Server;

/// <summary>Accepts clients on the pipe and serves each one on its own session.</summary>
internal sealed class DaemonServer
{
	private readonly ILogger<DaemonServer> _logger;
	private readonly DaemonOptions _options;
	private readonly Router _router;
	private readonly ClientSessions _sessions;

	internal DaemonServer(DaemonOptions options, Router router, ClientSessions sessions, ILogger<DaemonServer> logger)
	{
		_options = options;
		_router = router;
		_sessions = sessions;
		_logger = logger;
	}

	/// <summary>How many clients are connected.</summary>
	public int ClientCount => _sessions.Count;

	/// <summary>Accepts clients until <paramref name="ct" /> is cancelled, then disconnects them all.</summary>
	/// <param name="ct">Stops the server.</param>
	public async Task RunAsync(CancellationToken ct)
	{
		var pipe = Listen();
		_logger.LogInformation("Ready on pipe {Pipe}.", _options.PipeName);
		try
		{
			while (!ct.IsCancellationRequested)
			{
				try
				{
					await pipe.WaitForConnectionAsync(ct).ConfigureAwait(false);
				}
				catch (IOException exception)
				{
					// Windows reports a client that left before it was accepted this way; the others must still be served.
					_logger.LogDebug(exception, "A client left before it was accepted.");
					var left = pipe;
					pipe = Listen();
					await left.DisposeAsync().ConfigureAwait(false);
					continue;
				}

				// On Unix the last pipe that closes takes the clients that wait to be accepted with it, so the next one
				// opens before this client can leave.
				var client = pipe;
				pipe = Listen();
				Serve(client);
			}
		}
		catch (OperationCanceledException) when (ct.IsCancellationRequested)
		{
		}
		finally
		{
			await pipe.DisposeAsync().ConfigureAwait(false);
			await Task.WhenAll(_sessions.All.Select(session => session.DisposeAsync().AsTask())).ConfigureAwait(false);
		}
	}

	private NamedPipeServerStream Listen()
	{
		return new NamedPipeServerStream(_options.PipeName, PipeDirection.InOut,
			NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte,
			PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
	}

	private void Serve(Stream pipe)
	{
		var session = new ClientSession(pipe, _router, _options.ChannelCapacity, _logger);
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