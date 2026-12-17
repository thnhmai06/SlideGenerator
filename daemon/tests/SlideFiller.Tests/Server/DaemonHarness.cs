/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Tests
 * File: DaemonHarness.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using SlideFiller.Application.Documents.Messages;
using SlideFiller.Application.Generation.Messages;
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Application.Settings.Messages;
using SlideFiller.Application.Storage.Ports;
using SlideFiller.Application.Workflows;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Application.Workflows.Models;
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Application.Workflows.Services;
using SlideFiller.Client;
using SlideFiller.Domain.Workflows.Workflows;
using SlideFiller.Server;

namespace SlideFiller.Tests.Server;

/// <summary>An in-process daemon on a pipe of its own, with the test workflow kind and a fake store.</summary>
internal sealed class DaemonHarness : IAsyncDisposable
{
	private readonly ServiceProvider _services;
	private readonly CancellationTokenSource _stop = new();

	private DaemonHarness(int capacity, bool daemon)
	{
		PipeName = $"SlideFiller-test-{Guid.NewGuid().ToString("N")[..8]}";
		var services = new ServiceCollection();
		var logs = Substitute.For<IFileLoggerFactory>();
		logs.CreateFile(default!).ReturnsForAnyArgs(Substitute.For<ILoggerFactory>());
		services.AddSingleton(logs);
		services.AddSingleton(Substitute.For<IWorkspace>());
		services.AddSingleton(Substitute.For<IFileStore>());
		services.AddSingleton(Substitute.For<ILogFileReader>());
		services.AddSingleton(Substitute.For<IWorkflowStore>());
		services.AddSingleton<IStateCodec, JsonCodec>();
		services.AddSingleton<IWorkflowFactory, GatedFactory>();
		services.AddSingleton(new JobGate(() => 5));
		services.AddWorkflowRuntime();
		FakeHandlerPorts(services);
		services.AddDaemon(new DaemonOptions { PipeName = PipeName, ChannelCapacity = capacity });
		_services = services.BuildServiceProvider();
		Server = _services.GetRequiredService<DaemonServer>();
		Run = daemon ? Daemon.RunAsync(_services, TimeSpan.FromMinutes(5), _stop.Token) : Server.RunAsync(_stop.Token);
	}

	/// <summary>The pipe the daemon listens on.</summary>
	public string PipeName { get; }

	/// <summary>The run of the server, or of the whole daemon when it was started with <c>daemon: true</c>.</summary>
	public Task Run { get; }

	/// <summary>The server.</summary>
	public DaemonServer Server { get; }

	/// <summary>The runtime the daemon's handlers use.</summary>
	public Runtime Runtime => _services.GetRequiredService<Runtime>();

	/// <summary>How long a test waits for anything.</summary>
	public static TimeSpan Timeout => TimeSpan.FromSeconds(15);

	/// <inheritdoc />
	public async ValueTask DisposeAsync()
	{
		await _stop.CancelAsync();
		await Run.WaitAsync(Timeout);
		await Runtime.ShutdownAsync();
		await _services.DisposeAsync();
	}

	// Mediator creates every handler up front, so each port a handler asks for needs some registration.
	private static void FakeHandlerPorts(IServiceCollection services)
	{
		var registered = services.Select(d => d.ServiceType).ToHashSet();
		var ports = new[]
				{ typeof(PauseWorkflow), typeof(StartGeneration), typeof(GetSettings), typeof(SummarizeWorkbook) }
			.SelectMany(t => t.Assembly.GetExportedTypes())
			.Where(t => t.Name.EndsWith("Handler", StringComparison.Ordinal))
			.SelectMany(t => t.GetConstructors().SelectMany(c => c.GetParameters()))
			.Select(p => p.ParameterType)
			.Where(t => t.IsInterface && !t.IsGenericType && !registered.Contains(t) && t != typeof(IPublisher));
		foreach (var port in ports.Distinct())
			services.AddSingleton(port, _ => Substitute.For([port], []));
	}

	/// <summary>The fake behind a port the handlers use, for a test to script.</summary>
	/// <typeparam name="T">The port.</typeparam>
	public T Port<T>() where T : class
	{
		return _services.GetRequiredService<T>();
	}

	/// <summary>Starts a daemon whose clients may fall <paramref name="capacity" /> events behind.</summary>
	/// <param name="capacity">The event queue size of a client.</param>
	/// <param name="daemon">Runs <see cref="SlideFiller.Daemon.RunAsync" /> (recovery, idle stop, shutdown) instead of the server alone.</param>
	public static DaemonHarness Start(int capacity = 10_000, bool daemon = false)
	{
		return new DaemonHarness(capacity, daemon);
	}

	/// <summary>Connects a client and makes sure the daemon has registered it.</summary>
	public async Task<TestClient> ConnectAsync()
	{
		var client = await DaemonClient.ConnectAsync(PipeName, TimeSpan.FromSeconds(10)).WaitAsync(Timeout);
		var seen = new TestClient(client);
		await client.SendAsync(new ListWorkflows(WorkflowFilter.All)).WaitAsync(Timeout);
		return seen;
	}

	/// <summary>Starts a <see cref="GatedWorkflow" /> in the daemon.</summary>
	public async Task<GatedWorkflow> StartWorkflowAsync()
	{
		var workflow = new GatedWorkflow(WorkflowId.New());
		await Runtime.StartAsync(workflow).WaitAsync(Timeout);
		return workflow;
	}
}

/// <summary>A connected client that records the events it receives.</summary>
public sealed class TestClient : IAsyncDisposable, IObserver<Event>
{
	private readonly List<Event> _seen = [];
	private readonly IDisposable _subscription;
	private readonly List<(Func<Event, bool> Match, TaskCompletionSource<Event> Done)> _waiting = [];

	/// <summary>Wraps a client.</summary>
	public TestClient(DaemonClient client)
	{
		Client = client;
		_subscription = client.Events.Subscribe(this);
		client.Disconnected += () => DisconnectedSignal.TrySetResult();
	}

	/// <summary>The client.</summary>
	public DaemonClient Client { get; }

	/// <summary>Completes when the client lost its connection.</summary>
	public TaskCompletionSource DisconnectedSignal { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

	/// <inheritdoc />
	public async ValueTask DisposeAsync()
	{
		_subscription.Dispose();
		await Client.DisposeAsync();
	}

	/// <inheritdoc />
	public void OnNext(Event value)
	{
		lock (_seen)
		{
			_seen.Add(value);
			foreach (var (match, done) in _waiting.Where(w => w.Match(value)).ToList())
			{
				done.TrySetResult(value);
				_waiting.RemoveAll(w => w.Done == done);
			}
		}
	}

	/// <inheritdoc />
	public void OnError(Exception error)
	{
	}

	/// <inheritdoc />
	public void OnCompleted()
	{
	}

	/// <summary>Waits for an event, including one that already arrived.</summary>
	/// <param name="match">Picks the event.</param>
	public Task<Event> WaitForAsync(Func<Event, bool> match)
	{
		lock (_seen)
		{
			var found = _seen.FirstOrDefault(match);
			if (found is not null)
				return Task.FromResult(found);

			var done = new TaskCompletionSource<Event>(TaskCreationOptions.RunContinuationsAsynchronously);
			_waiting.Add((match, done));
			return done.Task.WaitAsync(DaemonHarness.Timeout);
		}
	}
}