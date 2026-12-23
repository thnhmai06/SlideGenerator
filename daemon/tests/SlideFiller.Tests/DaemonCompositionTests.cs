/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Tests
 * File: DaemonCompositionTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Net;
using System.Net.Sockets;
using System.Text;
using FluentAssertions;
using Mediator;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SlideFiller.Application.Logging.Models;
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Application.Generation.Logic;
using SlideFiller.Application.Generation.Messages;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Settings.Messages;
using SlideFiller.Application.Updates.Messages;
using SlideFiller.Domain.Updates;
using SlideFiller.Application.Workflows.Models;
using SlideFiller.Client;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Infrastructure.Storage.Services;
using SlideFiller.Server;
using Xunit;
using WorkflowsRegistration = SlideFiller.Infrastructure.Workflows.Registration;

namespace SlideFiller.Tests;

/// <summary>
///     Composes the real container against a temporary user folder: every handler resolves, and a daemon run in
///     process answers a client.
/// </summary>
public sealed class DaemonCompositionTests : IDisposable
{
	private readonly string _userPath = Path.Combine(Path.GetTempPath(), $"sg-user-{Guid.NewGuid():N}");

	/// <summary>Points the user folder at a temporary one and creates the database.</summary>
	public DaemonCompositionTests()
	{
		Environment.SetEnvironmentVariable(NameAndPaths.UserPathVariable, _userPath);
		NameAndPaths.InitializeDirectories();
		var database = new SqliteConnectionStringBuilder(NameAndPaths.DataFolder.DataFile.ConnectionString);
		WorkflowsRegistration.MigrateDatabase(database);
	}

	/// <summary>Restores the user folder and removes the temporary one.</summary>
	public void Dispose()
	{
		Environment.SetEnvironmentVariable(NameAndPaths.UserPathVariable, null);
		SqliteConnection.ClearAllPools();
		if (Directory.Exists(_userPath)) Directory.Delete(_userPath, true);
	}

	private static ServiceProvider Compose(DaemonOptions? options = null)
	{
		var services = new ServiceCollection();
		Composition.Compose(services, new ConfigurationBuilder().Build(), options);
		return services.BuildServiceProvider(new ServiceProviderOptions
			{ ValidateOnBuild = true, ValidateScopes = true });
	}

	/// <summary>The container validates, and a request of each module reaches its handler.</summary>
	[Fact]
	public async Task Compose_ValidatesAndResolvesAHandlerOfEveryModule()
	{
		await using var provider = Compose();
		var sender = provider.GetRequiredService<ISender>();

		(await sender.Send(new CompileGeneration(new GenerationRequest("x", Path.GetTempPath(), OutputType.Pptx, false,
			false, new Recipe([]))))).Should().BeEmpty();
		(await sender.Send(new GetSettings())).Should().NotBeNull();
		await sender.Send(new CheckUpdate());
		(await sender.Send(new GetUpdate())).Status.Should().Be(UpdateStatus.Idle);
	}

	/// <summary>The run log writes content through the host's writer, in its wire form.</summary>
	[Fact]
	public async Task RunLog_Content_IsWrittenWithTypeAndData()
	{
		await using var provider = Compose();
		var run = Guid.NewGuid().ToString();
		var path = Path.Combine(_userPath, $"{run}.log");
		using (var log = provider.GetRequiredService<IRunLogFactory>().Open(path, _ => { }))
		{
			log.At("job", "j").Write(LogLevel.Information, new WorkflowStarted(3));
		}

		(await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)).Should()
			.Contain($"\"workflow\":\"{run}\"").And.Contain("""
				"job":"j","workbook":null,"slide":null},"attempt":1,"content":{"type":"Workflow.Started","files":3}
				""");
	}

	/// <summary>A link that redirects to itself is given up after ten steps.</summary>
	[Fact]
	public async Task DownloadClient_EndlessRedirect_StopsAfterTenSteps()
	{
		await using var provider = Compose();
		using var server = new TcpListener(IPAddress.Loopback, 0);
		server.Start();
		var url = $"http://127.0.0.1:{((IPEndPoint)server.LocalEndpoint).Port}/";
		var requests = 0;
		var serving = Task.Run(async () =>
		{
			while (true)
			{
				using var client = await server.AcceptTcpClientAsync();
				await using var stream = client.GetStream();
				_ = await stream.ReadAsync(new byte[4096]);
				requests++;
				await stream.WriteAsync(Encoding.ASCII.GetBytes(
					$"HTTP/1.1 302 Found\r\nLocation: {url}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"));
			}
		}, TestContext.Current.CancellationToken);

		using var http = provider.GetRequiredService<IHttpClientFactory>().CreateClient(HttpClients.Download);
		using var response = await http.GetAsync(url, TestContext.Current.CancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.Found);
		requests.Should().Be(11, "the first request plus ten redirects");
		server.Stop();
		await ((Func<Task>)(() => serving)).Should().ThrowAsync<Exception>();
	}

	/// <summary>A composed daemon serves a client over its pipe, and stops when told to.</summary>
	[Fact]
	public async Task RunAsync_ServesAClientAndStopsOnRequest()
	{
		var pipe = $"SlideFiller-test-{Guid.NewGuid().ToString("N")[..8]}";
		await using var provider = Compose(new DaemonOptions { PipeName = pipe });
		using var stop = new CancellationTokenSource();
		var run = Daemon.RunAsync(provider, TimeSpan.FromMinutes(5), stop.Token);

		await using (var client = await DaemonClient.ConnectAsync(pipe, TimeSpan.FromSeconds(10)))
		{
			(await client.ListWorkflowsAsync()).Workflows.Should().BeEmpty();
			(await client.GetSettingsAsync()).Settings.Should().NotBeNull();
			(await client.GetUpdateAsync()).Update.Status.Should().Be(UpdateStatus.Idle);
			var info = await client.GetInfoAsync();
			info.Folders.Logs.Should().Be(Path.Combine(_userPath, "Logs"));
			info.Version.Should().NotBeEmpty();
		}

		await stop.CancelAsync();
		await run.WaitAsync(TimeSpan.FromSeconds(10));
	}

	/// <summary>With no client and no workflow, the daemon stops by itself once the idle time has passed.</summary>
	[Fact]
	public async Task RunAsync_NoClientNoWorkflow_StopsAfterIdleTimeout()
	{
		await using var provider = Compose(new DaemonOptions
			{ PipeName = $"SlideFiller-test-{Guid.NewGuid().ToString("N")[..8]}" });

		await Daemon.RunAsync(provider, TimeSpan.FromMilliseconds(300), CancellationToken.None)
			.WaitAsync(TimeSpan.FromSeconds(10));
	}
}
