/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Client
 * File: DaemonClient.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.IO.Pipes;
using System.Text.Json;
using Mediator;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Protocol;
using StreamJsonRpc;

namespace SlideFiller.Client;

/// <summary>A connection to the daemon: sends requests and receives its events.</summary>
public sealed class DaemonClient : IAsyncDisposable
{
	private readonly EventStream _events = new();
	private readonly IPublisher? _publisher;
	private readonly JsonRpc _rpc;

	private DaemonClient(Stream stream, IPublisher? publisher)
	{
		_publisher = publisher;
		_rpc = new JsonRpc(new LengthHeaderMessageHandler(stream, stream, new SystemTextJsonFormatter()));
		_rpc.AddLocalRpcTarget(new Receiver(this));
		_rpc.Disconnected += (_, _) => Disconnected?.Invoke();
		_rpc.StartListening();
	}

	/// <summary>Every event the daemon pushes.</summary>
	public IObservable<Event> Events => _events;

	/// <inheritdoc />
	public ValueTask DisposeAsync()
	{
		_rpc.Dispose();
		return ValueTask.CompletedTask;
	}

	/// <summary>Raised once when the connection ends, whoever ended it.</summary>
	public event Action? Disconnected;

	/// <summary>Connects to the daemon, retrying with backoff until <paramref name="timeout" />.</summary>
	/// <param name="pipeName">The pipe; the current user's by default.</param>
	/// <param name="timeout">How long to keep trying; 5 seconds by default.</param>
	/// <param name="publisher">When set, every event is also published here.</param>
	/// <param name="ct">Cancels the attempt.</param>
	public static async Task<DaemonClient> ConnectAsync(string? pipeName = null, TimeSpan? timeout = null,
		IPublisher? publisher = null, CancellationToken ct = default)
	{
		var name = pipeName ?? PipeName.Current;
		var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(5));
		var delay = TimeSpan.FromMilliseconds(50);
		while (true)
		{
			var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut,
				PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
			try
			{
				await pipe.ConnectAsync(250, ct).ConfigureAwait(false);
				return new DaemonClient(pipe, publisher);
			}
			catch (Exception exception) when (exception is TimeoutException or IOException)
			{
				await pipe.DisposeAsync().ConfigureAwait(false);
				if (DateTime.UtcNow + delay > deadline)
					throw new TimeoutException($"The daemon is not listening on '{name}'.", exception);
				await Task.Delay(delay, ct).ConfigureAwait(false);
				delay = TimeSpan.FromMilliseconds(Math.Min(delay.TotalMilliseconds * 2, 500));
			}
			catch
			{
				await pipe.DisposeAsync().ConfigureAwait(false);
				throw;
			}
		}
	}

	/// <summary>Connects; when nothing listens, calls <paramref name="start" /> once and keeps trying for 10 seconds.</summary>
	/// <param name="start">Starts the daemon, detached. The caller knows how.</param>
	/// <param name="pipeName">The pipe; the current user's by default.</param>
	/// <param name="publisher">When set, every event is also published here.</param>
	/// <param name="ct">Cancels the attempt.</param>
	public static async Task<DaemonClient> ConnectOrStartAsync(Action start, string? pipeName = null,
		IPublisher? publisher = null, CancellationToken ct = default)
	{
		try
		{
			return await ConnectAsync(pipeName, TimeSpan.FromMilliseconds(300), publisher, ct).ConfigureAwait(false);
		}
		catch (TimeoutException)
		{
			start();
			return await ConnectAsync(pipeName, TimeSpan.FromSeconds(10), publisher, ct).ConfigureAwait(false);
		}
	}

	/// <summary>Sends a request to the daemon.</summary>
	/// <typeparam name="T">The result type.</typeparam>
	/// <param name="request">The request; its type must be in the <see cref="MessageCatalog" />.</param>
	/// <param name="ct">Cancels the wait.</param>
	/// <exception cref="DaemonException">The daemon rejected or failed the request.</exception>
	public async Task<T> SendAsync<T>(IRequest<T> request, CancellationToken ct = default)
	{
		var type = request.GetType();
		var name = MessageCatalog.NameOf(type) ??
		           throw new ArgumentException($"{type.Name} is not in the message catalog.", nameof(request));
		var body = JsonSerializer.SerializeToElement(request, type, ProtocolJson.Options);
		try
		{
			var result = await _rpc.InvokeWithCancellationAsync<JsonElement>(RpcContract.SendMethod, [name, body], ct)
				.ConfigureAwait(false);
			return result.Deserialize<T>(ProtocolJson.Options)!;
		}
		catch (RemoteInvocationException exception)
		{
			throw new DaemonException(exception.ErrorCode, exception.Message);
		}
	}

	/// <summary>
	///     Asks the daemon to stop. The daemon may close the pipe before its reply arrives, so a closed pipe counts as
	///     success.
	///     The process may still be pausing its workflows when this returns.
	/// </summary>
	/// <param name="ct">Cancels the wait.</param>
	/// <exception cref="DaemonException">The daemon rejected or failed the request.</exception>
	public async Task ShutdownAsync(CancellationToken ct = default)
	{
		try
		{
			await SendAsync(new ShutdownDaemon(), ct).ConfigureAwait(false);
		}
		catch (Exception exception) when
			(exception is ConnectionLostException or ObjectDisposedException or IOException)
		{
		}
	}

	private async Task Receive(string type, JsonElement body)
	{
		if (!MessageCatalog.TryGetEvent(type, out var eventType))
			return;

		Event? @event;
		try
		{
			@event = body.Deserialize(eventType, ProtocolJson.Options) as Event;
		}
		catch (JsonException)
		{
			return;
		}

		if (@event is null)
			return;

		_events.Publish(@event);
		if (_publisher is not null)
			await _publisher.Publish((object)@event).ConfigureAwait(false);
	}

	/// <summary>The RPC target that takes the daemon's notifications.</summary>
	private sealed class Receiver(DaemonClient client)
	{
		[JsonRpcMethod(RpcContract.EventMethod)]
		public Task Event(string type, JsonElement body)
		{
			return client.Receive(type, body);
		}
	}
}