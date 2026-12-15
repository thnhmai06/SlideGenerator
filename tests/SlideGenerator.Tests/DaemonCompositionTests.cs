/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Tests
 * File: DaemonCompositionTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using Mediator;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SlideGenerator.Application.Generation.Messages;
using SlideGenerator.Application.Settings.Messages;
using SlideGenerator.Application.Workflows.Messages;
using SlideGenerator.Application.Workflows.Models;
using SlideGenerator.Client;
using SlideGenerator.Host.Daemon;
using SlideGenerator.Infrastructure.Storage.Services;
using Xunit;
using Registration = SlideGenerator.Infrastructure.Generation.Registration;
using WorkflowsRegistration = SlideGenerator.Infrastructure.Workflows.Registration;

namespace SlideGenerator.Tests;

/// <summary>
///     Composes the real container against a temporary user folder: every handler resolves, and a daemon run in
///     process answers a client. Needs no Syncfusion license.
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
		Registration.MigrateDatabase(database);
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

		(await sender.Send(new ListRecipes())).Should().BeEmpty();
		(await sender.Send(new GetSettings())).Should().NotBeNull();
		(await sender.Send(new ListWorkflows(WorkflowFilter.Active))).Should().BeEmpty();
	}

	/// <summary>A composed daemon serves a client over its pipe, and stops when told to.</summary>
	[Fact]
	public async Task RunAsync_ServesAClientAndStopsOnRequest()
	{
		var pipe = $"SlideGenerator-test-{Guid.NewGuid().ToString("N")[..8]}";
		await using var provider = Compose(new DaemonOptions { PipeName = pipe });
		using var stop = new CancellationTokenSource();
		var run = Daemon.RunAsync(provider, TimeSpan.FromMinutes(5), stop.Token);

		await using (var client = await DaemonClient.ConnectAsync(pipe, TimeSpan.FromSeconds(10)))
		{
			(await client.SendAsync(new ListWorkflows(WorkflowFilter.Active))).Should().BeEmpty();
			(await client.SendAsync(new GetSettings())).Should().NotBeNull();
		}

		await stop.CancelAsync();
		await run.WaitAsync(TimeSpan.FromSeconds(10));
	}

	/// <summary>With no client and no workflow, the daemon stops by itself once the idle time has passed.</summary>
	[Fact]
	public async Task RunAsync_NoClientNoWorkflow_StopsAfterIdleTimeout()
	{
		await using var provider = Compose(new DaemonOptions { PipeName = $"SlideGenerator-test-{Guid.NewGuid().ToString("N")[..8]}" });

		await Daemon.RunAsync(provider, TimeSpan.FromMilliseconds(300), CancellationToken.None)
			.WaitAsync(TimeSpan.FromSeconds(10));
	}
}