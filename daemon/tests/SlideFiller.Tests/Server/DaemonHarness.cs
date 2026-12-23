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
using Serilog;
using Serilog.Core;
using SlideFiller.Application.Documents.Messages;
using SlideFiller.Application.Generation.Messages;
using SlideFiller.Application.Logging.Models;
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Application.Settings.Messages;
using SlideFiller.Application.Storage.Ports;
using SlideFiller.Application.Updates;
using SlideFiller.Application.Updates.Messages;
using SlideFiller.Application.Updates.Ports;
using SlideFiller.Application.Workflows;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Application.Workflows.Models;
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Application.Workflows.Services;
using SlideFiller.Client;
using SlideFiller.Domain.Workflows.Workflows;
using Workflow = SlideFiller.Application.Workflows.Services.Workflow;
using SlideFiller.Infrastructure.Logging.Adapters;
using SlideFiller.Infrastructure.Logging.Services;
using SlideFiller.Server;
using ILogger = Serilog.ILogger;

namespace SlideFiller.Tests.Server;

/// <summary>An in-process daemon on a pipe of its own, with the test workflow kind and a fake store.</summary>
internal sealed class DaemonHarness : IAsyncDisposable
{
	private readonly string _logFile = Path.Combine(Path.GetTempPath(), $"sg-daemon-log-{Guid.NewGuid():N}.log");
	private readonly ServiceProvider _services;
	private readonly CancellationTokenSource _stop = new();
	private readonly Logger? _system;

	private DaemonHarness(int capacity, bool daemon, bool log, TimeSpan idle)
	{
		PipeName = $"SlideFiller-test-{Guid.NewGuid().ToString("N")[..8]}";
		var services = new ServiceCollection();
		services.AddSingleton(Substitute.For<IRunLogFactory>());
		services.AddSingleton(Substitute.For<IWorkspace>());
		services.AddSingleton(Substitute.For<IFileStore>());
		services.AddSingleton(Substitute.For<ISystemLogReader>());
		services.AddSingleton(Substitute.For<IWorkflowStore>());
		services.AddSingleton<IStateCodec, JsonCodec>();
		services.AddSingleton<IWorkflowFactory, GatedFactory>();
		services.AddSingleton<PlaceLimit>(() => 5);
		services.AddWorkflowRuntime();
		services.AddSingleton(Substitute.For<IUpdateSource>());
		services.AddUpdateApplication();
		FakeHandlerPorts(services);
		DaemonLog? daemonLog = null;
		if (log)
		{
			// A logger of its own, never the process-global Log.Logger, so tests cannot leak sinks into each other.
			daemonLog = new DaemonLog(_logFile);
			_system = new LoggerConfiguration().MinimumLevel.Information()
				.WriteTo.Sink(new SystemLogSink(_logFile, daemonLog.Write))
				.CreateLogger();
			services.AddLogging(builder => builder.AddSerilog(_system));
			services.AddSingleton<ISystemLogReader>(new SystemLogReader());
		}

		services.AddSingleton<Func<WorkflowId, RunShape>>(provider => id =>
			Shape(provider.GetRequiredService<Runtime>().All.First(workflow => workflow.Id == id)));
		services.AddDaemon(new DaemonOptions { PipeName = PipeName, ChannelCapacity = capacity }, daemonLog);
		_services = services.BuildServiceProvider();
		// Daemon.RunAsync attaches the publisher itself; the server alone does not.
		if (!daemon) daemonLog?.Attach(_services.GetRequiredService<EventRelay>().Announce);
		Server = _services.GetRequiredService<DaemonServer>();
		Run = daemon ? Daemon.RunAsync(_services, idle, _stop.Token) : Server.RunAsync(_stop.Token);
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

	/// <summary>The daemon's own log of this run, written to a temporary file; only with <c>log: true</c>.</summary>
	public ILogger SystemLog => _system ?? throw new InvalidOperationException("Started without a log.");

	/// <summary>The entries of the daemon's log file, read back.</summary>
	public IReadOnlyList<SystemLine> LogFile =>
		[.. new SystemLogReader().ReadAll(_logFile)];

	/// <inheritdoc />
	public async ValueTask DisposeAsync()
	{
		await _stop.CancelAsync();
		await Run.WaitAsync(Timeout);
		await Runtime.ShutdownAsync();
		await _services.DisposeAsync();
		if (_system is not null) await _system.DisposeAsync();
		File.Delete(_logFile);
	}

	/// <summary>Asks the daemon to stop, as a signal does.</summary>
	public Task StopAsync()
	{
		return _stop.CancelAsync();
	}

	// The test runs have one workbook each, named after the run.
	private static RunShape Shape(Workflow run)
	{
		return new RunShape("/out", $"/logs/{run.Id}.log", run.Jobs.ToDictionary(job => job.Id,
			job => new FileShape(run.Id.ToString(), "/in/a.xlsx", "S", $"/out/{job.Id}.pptx")));
	}

	// Mediator creates every handler up front, so each port a handler asks for needs some registration.
	private static void FakeHandlerPorts(IServiceCollection services)
	{
		var registered = services.Select(d => d.ServiceType).ToHashSet();
		var ports = new[]
			{
				typeof(PauseWorkflows), typeof(RunGeneration), typeof(GetSettings), typeof(SummarizeWorkbook),
				typeof(GetUpdate)
			}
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
	/// <param name="daemon">
	///     Runs <see cref="SlideFiller.Daemon.RunAsync" /> (recovery, idle stop, shutdown) instead of the
	///     server alone.
	/// </param>
	/// <param name="log">Gives the daemon a log of its own, with the sink that numbers and announces its entries.</param>
	/// <param name="idle">How long the daemon waits with nothing to do before it stops; five minutes by default.</param>
	public static DaemonHarness Start(int capacity = 10_000, bool daemon = false, bool log = false,
		TimeSpan? idle = null)
	{
		return new DaemonHarness(capacity, daemon, log, idle ?? TimeSpan.FromMinutes(5));
	}

	/// <summary>Connects a client and makes sure the daemon has registered it.</summary>
	public async Task<TestClient> ConnectAsync()
	{
		var client = await DaemonClient.ConnectAsync(PipeName, TimeSpan.FromSeconds(10)).WaitAsync(Timeout);
		var seen = new TestClient(client);
		await client.ListWorkflowsAsync().WaitAsync(Timeout);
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
public sealed class TestClient : IAsyncDisposable, IObserver<object>
{
	private readonly List<object> _seen = [];
	private readonly IDisposable _subscription;
	private readonly List<(Func<object, bool> Match, TaskCompletionSource<object> Done)> _waiting = [];

	/// <summary>Wraps a client.</summary>
	public TestClient(DaemonClient client)
	{
		Client = client;
		_subscription = client.Events.Subscribe(this);
		client.Disconnected += () => DisconnectedSignal.TrySetResult();
	}

	/// <summary>The client.</summary>
	public DaemonClient Client { get; }

	/// <summary>The events received so far, in order.</summary>
	public IReadOnlyList<object> Seen
	{
		get
		{
			lock (_seen)
			{
				return [.. _seen];
			}
		}
	}

	/// <summary>Completes when the client lost its connection.</summary>
	public TaskCompletionSource DisconnectedSignal { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

	/// <inheritdoc />
	public async ValueTask DisposeAsync()
	{
		_subscription.Dispose();
		await Client.DisposeAsync();
	}

	/// <inheritdoc />
	public void OnNext(object value)
	{
		lock (_seen)
		{
			_seen.Add(value);
			foreach (var (_, done) in _waiting.Where(w => w.Match(value)).ToList())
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
	public Task<object> WaitForAsync(Func<object, bool> match)
	{
		lock (_seen)
		{
			var found = _seen.FirstOrDefault(match);
			if (found is not null)
				return Task.FromResult(found);

			var done = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
			_waiting.Add((match, done));
			return done.Task.WaitAsync(DaemonHarness.Timeout);
		}
	}
}