/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Host.Daemon.Tests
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
using SlideGenerator.Application.Documents.Messages;
using SlideGenerator.Application.Generation.Messages;
using SlideGenerator.Application.Logging.Ports;
using SlideGenerator.Application.Settings.Messages;
using SlideGenerator.Application.Storage.Ports;
using SlideGenerator.Application.Workflows;
using SlideGenerator.Application.Workflows.Messages;
using SlideGenerator.Application.Workflows.Models;
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Client;
using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Host.Daemon.Tests;

/// <summary>An in-process daemon on a pipe of its own, with the test workflow kind and a fake store.</summary>
public sealed class DaemonHarness : IAsyncDisposable
{
	private readonly Task _run;
	private readonly ServiceProvider _services;
	private readonly CancellationTokenSource _stop = new();

	private DaemonHarness(int capacity)
	{
		PipeName = $"SlideGenerator-test-{Guid.NewGuid().ToString("N")[..8]}";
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
		_run = Server.RunAsync(_stop.Token);
	}

	/// <summary>The pipe the daemon listens on.</summary>
	public string PipeName { get; }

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
		await _run.WaitAsync(Timeout);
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
	public static DaemonHarness Start(int capacity = 10_000)
	{
		return new DaemonHarness(capacity);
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