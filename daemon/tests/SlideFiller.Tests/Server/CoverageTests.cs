/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Tests
 * File: CoverageTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Reflection;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using SlideFiller.Protocol.Contract;
using SlideFiller.Server;
using Xunit;
using AppContent = SlideFiller.Application.Logging.Models.LogContent;
using AppEvent = SlideFiller.Application.Workflows.Messages.Event;
using Failure = SlideFiller.Shared.Problem;

namespace SlideFiller.Tests.Server;

/// <summary>Nothing of the daemon is left without a place on the wire.</summary>
public sealed class CoverageTests
{
	/// <summary>Every request of the contract has a route, and no route is outside it.</summary>
	[Fact]
	public async Task Router_Routes_AreTheRequestsOfTheContract()
	{
		await using var daemon = DaemonHarness.Start();

		daemon.Port<Router>().Names.Should().BeEquivalentTo(MessageCatalog.Requests.Keys);
	}

	/// <summary>Clients hear of every event of the daemon.</summary>
	[Fact]
	public async Task Relay_EveryEvent_IsTold()
	{
		await using var daemon = DaemonHarness.Start();
		var relay = daemon.Port<EventRelay>();

		var events = Concrete<AppEvent>();

		events.Should().NotBeEmpty();
		events.Where(type => !relay.Relays(type)).Should().BeEmpty();
	}

	/// <summary>Every problem of any assembly has a name on the wire.</summary>
	[Fact]
	public void Names_EveryProblem_IsListed()
	{
		Concrete<Failure>().Where(type => !ProblemNames.Lists(type)).Should().BeEmpty();
	}

	/// <summary>Every log content of any assembly has a wire form.</summary>
	[Fact]
	public void Names_EveryLogContent_IsListed()
	{
		var contents = Concrete<AppContent>();

		contents.Should().NotBeEmpty();
		contents.Where(type => !WireModels.Lists(type)).Should().BeEmpty();
	}

	private static List<Type> Concrete<T>()
	{
		return Directory.EnumerateFiles(AppContext.BaseDirectory, "SlideFiller*.dll")
			.Where(path => !path.EndsWith(".Tests.dll", StringComparison.Ordinal))
			.Select(path => Assembly.Load(Path.GetFileNameWithoutExtension(path)))
			.SelectMany(assembly => assembly.GetTypes())
			.Where(type => !type.IsAbstract && type.IsAssignableTo(typeof(T)))
			.ToList();
	}
}
