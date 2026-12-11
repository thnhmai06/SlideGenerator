/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Host.Daemon
 * File: ClientSession.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.Json;
using System.Threading.Channels;
using Mediator;
using Microsoft.Extensions.Logging;
using SlideGenerator.Protocol;
using StreamJsonRpc;

namespace SlideGenerator.Host.Daemon;

/// <summary>An event already turned into its wire form.</summary>
/// <param name="Name">The catalog name.</param>
/// <param name="Body">The serialized event.</param>
internal readonly record struct WireEvent(string Name, JsonElement Body);

/// <summary>One connected client: its JSON-RPC peer and the queue of events waiting for it.</summary>
internal sealed class ClientSession : IAsyncDisposable
{
	private readonly int _capacity;
	private readonly Channel<WireEvent> _events;
	private readonly ILogger _logger;
	private readonly JsonRpc _rpc;
	private readonly CancellationTokenSource _stop = new();
	private int _disposed;
	private Task _pump = Task.CompletedTask;
	private readonly Stream _stream;

	/// <summary>Prepares to serve <paramref name="stream" />; nothing is read until <see cref="Start" />.</summary>
	/// <param name="stream">The connected pipe.</param>
	/// <param name="sender">Runs the requests.</param>
	/// <param name="capacity">The event queue size.</param>
	/// <param name="logger">The logger.</param>
	/// <param name="shutdown">Cancelled when the daemon stops.</param>
	public ClientSession(Stream stream, ISender sender, int capacity, ILogger logger, CancellationToken shutdown)
	{
		_stream = stream;
		_logger = logger;
		_capacity = capacity;
		_events = Channel.CreateBounded<WireEvent>(new BoundedChannelOptions(capacity)
		{
			SingleReader = true,
			FullMode = BoundedChannelFullMode.Wait
		});
		_rpc = new JsonRpc(new LengthHeaderMessageHandler(stream, stream, new SystemTextJsonFormatter()));
		_rpc.AddLocalRpcTarget(new Target(sender, logger, shutdown));
	}

	/// <summary>Starts answering requests and pushing events. Register the session before calling this.</summary>
	public void Start()
	{
		_rpc.StartListening();
		_pump = PumpAsync();
		_ = _rpc.Completion.ContinueWith(_ => _stop.Cancel(), TaskScheduler.Default);
	}

	/// <summary>Completes when the client is gone.</summary>
	public Task Completion => _pump;

	/// <summary>Queues an event; a client whose queue is full is disconnected.</summary>
	/// <param name="wire">The event.</param>
	public void Enqueue(WireEvent wire)
	{
		if (_events.Writer.TryWrite(wire) || _stop.IsCancellationRequested)
			return;

		_logger.LogWarning("A client fell {Capacity} events behind and was disconnected.", _capacity);
		_stop.Cancel();
	}

	/// <inheritdoc />
	public async ValueTask DisposeAsync()
	{
		if (Interlocked.Exchange(ref _disposed, 1) == 1)
			return;

		await _stop.CancelAsync().ConfigureAwait(false);
		await _pump.ConfigureAwait(false);
		_rpc.Dispose();
		await _stream.DisposeAsync().ConfigureAwait(false);
		_stop.Dispose();
	}

	private async Task PumpAsync()
	{
		try
		{
			await foreach (var wire in _events.Reader.ReadAllAsync(_stop.Token).ConfigureAwait(false))
				await _rpc.NotifyAsync(RpcContract.EventMethod, [wire.Name, wire.Body]).ConfigureAwait(false);
		}
		catch (OperationCanceledException)
		{
		}
		catch (Exception exception) when (exception is ConnectionLostException or ObjectDisposedException or IOException)
		{
		}
	}

	/// <summary>The RPC target: the trust boundary where wire text meets the catalog.</summary>
	private sealed class Target(ISender sender, ILogger logger, CancellationToken shutdown)
	{
		[JsonRpcMethod(RpcContract.SendMethod)]
		public async Task<JsonElement> Send(string message, JsonElement body)
		{
			if (!MessageCatalog.TryGetRequest(message, out var request))
				throw new LocalRpcException($"Unknown message '{Clean(message)}'.")
					{ ErrorCode = RpcContract.UnknownMessage };

			object? value;
			try
			{
				value = body.Deserialize(request.Message, ProtocolJson.Options);
			}
			catch (Exception exception) when (exception is JsonException or NotSupportedException)
			{
				throw new LocalRpcException($"Invalid body for '{request.Message.Name}': {Clean(exception.Message)}")
					{ ErrorCode = RpcContract.InvalidBody };
			}

			if (value is null)
				throw new LocalRpcException($"Invalid body for '{request.Message.Name}': it is empty.")
					{ ErrorCode = RpcContract.InvalidBody };

			try
			{
				var result = await sender.Send(value, shutdown).ConfigureAwait(false);
				return JsonSerializer.SerializeToElement(result, request.Result, ProtocolJson.Options);
			}
			catch (OperationCanceledException) when (shutdown.IsCancellationRequested)
			{
				throw new LocalRpcException("The daemon is stopping.") { ErrorCode = RpcContract.HandlerFailed };
			}
			catch (Exception exception)
			{
				logger.LogError(exception, "The handler of {Message} failed.", request.Message.Name);
				throw new LocalRpcException(Clean(exception.Message)) { ErrorCode = RpcContract.HandlerFailed };
			}
		}

		private static string Clean(string text)
		{
			var line = text.ReplaceLineEndings(" ");
			return line.Length > 200 ? line[..200] : line;
		}
	}
}
