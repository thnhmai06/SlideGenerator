/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller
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
using Microsoft.Extensions.Logging;
using SlideFiller.Protocol;
using SlideFiller.Protocol.Contract;
using SlideFiller.Shared;
using StreamJsonRpc;

namespace SlideFiller.Server;

/// <summary>An event already turned into its wire form.</summary>
/// <param name="Name">The catalog name.</param>
/// <param name="Body">The serialized event.</param>
internal readonly record struct WireEvent(string Name, JsonElement Body);

/// <summary>One connected client: its JSON-RPC peer and the queue of events waiting for it.</summary>
internal sealed class ClientSession : IAsyncDisposable
{
	private static readonly TimeSpan LastWrite = TimeSpan.FromSeconds(1);
	private readonly int _capacity;
	private readonly Channel<WireEvent> _events;
	private readonly ILogger _logger;
	private readonly JsonRpc _rpc;
	private readonly CancellationTokenSource _stop = new();
	private readonly Stream _stream;
	private int _disposed;
	private int _dropped;

	/// <summary>Prepares to serve <paramref name="stream" />; nothing is read until <see cref="Start" />.</summary>
	/// <param name="stream">The connected pipe.</param>
	/// <param name="router">Runs the requests.</param>
	/// <param name="capacity">The event queue size.</param>
	/// <param name="logger">The logger.</param>
	public ClientSession(Stream stream, Router router, int capacity, ILogger logger)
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
		_rpc.AddLocalRpcTarget(new Target(router, logger));
	}

	/// <summary>Completes when the client is gone.</summary>
	public Task Completion { get; private set; } = Task.CompletedTask;

	/// <inheritdoc />
	public async ValueTask DisposeAsync()
	{
		if (Interlocked.Exchange(ref _disposed, 1) == 1)
			return;

		await _stop.CancelAsync().ConfigureAwait(false);
		await Completion.ConfigureAwait(false);
		_rpc.Dispose();
		await _stream.DisposeAsync().ConfigureAwait(false);
		// _stop is not disposed: the connection's completion and a late event may still cancel it.
	}

	/// <summary>Starts answering requests and pushing events. Register the session before calling this.</summary>
	public void Start()
	{
		_rpc.StartListening();
		Completion = PumpAsync();
		_ = _rpc.Completion.ContinueWith(task =>
		{
			// Reading Exception observes it; a broken frame or a drop mid-message faults the connection.
			if (task.Exception is { } failure)
				_logger.LogWarning(failure.GetBaseException(), "A client connection failed and was closed.");
			_stop.Cancel();
		}, TaskScheduler.Default);
	}

	/// <summary>Queues an event; a client whose queue is full is disconnected.</summary>
	/// <param name="wire">The event.</param>
	public void Enqueue(WireEvent wire)
	{
		if (_events.Writer.TryWrite(wire) || _stop.IsCancellationRequested)
			return;

		// Once, even when several threads find the queue full: the warning below is itself an event for every
		// session, this one included, and must find it already gone instead of falling behind again.
		if (Interlocked.Exchange(ref _dropped, 1) == 1)
			return;

		_stop.Cancel();
		_logger.LogWarning("A client fell {Capacity} events behind and was disconnected.", _capacity);
	}

	private async Task PumpAsync()
	{
		try
		{
			await foreach (var wire in _events.Reader.ReadAllAsync(_stop.Token).ConfigureAwait(false))
				await FinishAsync(_rpc.NotifyAsync(RpcContract.EventMethod, wire.Name, wire.Body))
					.ConfigureAwait(false);
		}
		catch (OperationCanceledException)
		{
		}
		catch (Exception exception) when
			(exception is ConnectionLostException or ObjectDisposedException or IOException or TimeoutException)
		{
		}
	}

	// A client that hangs reads nothing, so a write to it never ends by itself. Once the session stops, the write under
	// way may still finish for a client that reads; for any other the connection is closed under it.
	private async Task FinishAsync(Task write)
	{
		try
		{
			await write.WaitAsync(_stop.Token).ConfigureAwait(false);
		}
		catch (OperationCanceledException) when (_stop.IsCancellationRequested)
		{
			// Nobody awaits a write that is given up, so its failure is observed here.
			_ = write.ContinueWith(static task => task.Exception, TaskContinuationOptions.OnlyOnFaulted);
			await write.WaitAsync(LastWrite).ConfigureAwait(false);
		}
	}

	/// <summary>The RPC target: the trust boundary where wire text meets the catalog.</summary>
	private sealed class Target(Router router, ILogger logger)
	{
		[JsonRpcMethod(RpcContract.SendMethod)]
		public async Task<JsonElement> Send(string message, JsonElement body)
		{
			if (!MessageCatalog.Requests.TryGetValue(message, out var types))
				throw Refused(RpcContract.UnknownMessage,
					new PlainProblem("Protocol.UnknownMessage", $"Unknown message '{Clean(message)}'."));

			Func<Task<object>> work;
			try
			{
				if (HasNull(body)) throw new ArgumentException("A body and the items of its lists cannot be null.");
				work = router.Translate(message, body.Deserialize(types.Request, ProtocolJson.Options)!);
			}
			// A missing discriminator is a NotSupportedException.
			catch (Exception exception) when (exception is JsonException or NotSupportedException or ArgumentException)
			{
				throw Refused(RpcContract.InvalidBody, new PlainProblem("Protocol.InvalidBody",
					$"Invalid body for '{message}': {Clean(exception.Message)}"));
			}

			try
			{
				var result = await work().ConfigureAwait(false);
				return JsonSerializer.SerializeToElement(result, types.Reply, ProtocolJson.Options);
			}
			catch (ProblemException exception)
			{
				throw Refused(RpcContract.HandlerFailed, ProblemNames.ToWire(exception.Problem));
			}
			catch (Exception exception)
			{
				logger.LogError(exception, "The handler of {Message} failed.", message);
				throw Refused(RpcContract.HandlerFailed, new PlainProblem("Daemon.Failed", Clean(exception.Message)));
			}
		}

		private static LocalRpcException Refused(int code, Protocol.Contract.Problem problem)
		{
			return new LocalRpcException(problem.Message)
			{
				ErrorCode = code,
				ErrorData = JsonSerializer.SerializeToElement(problem, ProtocolJson.Options)
			};
		}

		// The serializer checks a property that may not be null, but not the items of a list.
		private static bool HasNull(JsonElement body)
		{
			return body.ValueKind == JsonValueKind.Null || HasNullItem(body);
		}

		private static bool HasNullItem(JsonElement value)
		{
			return value.ValueKind switch
			{
				JsonValueKind.Object => value.EnumerateObject().Any(property => HasNullItem(property.Value)),
				JsonValueKind.Array => value.EnumerateArray()
					.Any(item => item.ValueKind == JsonValueKind.Null || HasNullItem(item)),
				_ => false
			};
		}

		private static string Clean(string text)
		{
			var line = text.ReplaceLineEndings(" ");
			return line.Length > 200 ? line[..200] : line;
		}
	}
}
