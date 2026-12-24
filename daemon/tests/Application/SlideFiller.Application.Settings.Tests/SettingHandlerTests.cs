/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Settings.Tests
 * File: SettingHandlerTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using NSubstitute;
using SlideFiller.Application.Settings.Handlers;
using SlideFiller.Application.Settings.Messages;
using SlideFiller.Application.Settings.Ports;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Domain.Settings;
using SlideFiller.Shared;
using Xunit;

namespace SlideFiller.Application.Settings.Tests;

/// <summary>Tests of the settings message handlers over a mocked manager.</summary>
public sealed class SettingHandlerTests
{
	private readonly IEventPublisher _events = Substitute.For<IEventPublisher>();

	private readonly ISettingManager _settings = Substitute.For<ISettingManager>();
	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	/// <summary>The current settings are returned as they are.</summary>
	[Fact]
	public async Task Handle_GetSettings_ReturnsCurrent()
	{
		var current = new Setting();
		_settings.Current.Returns(current);

		(await new GetSettingsHandler(_settings).Handle(new GetSettings(), Ct)).Should().BeSameAs(current);
	}

	/// <summary>An update goes to the manager, and what it stores is announced.</summary>
	[Fact]
	public async Task Handle_UpdateSettings_PublishesWhatWasStored()
	{
		var patch = new SettingPatch();
		var updated = new Setting();
		_settings.Update(patch, Arg.Any<Action<Setting>>()).Returns(call =>
		{
			call.Arg<Action<Setting>>()(updated);
			return Task.FromResult<Result<Setting>>(updated);
		});

		var result = await new UpdateSettingsHandler(_settings, _events).Handle(new UpdateSettings(patch), Ct);

		result.Value.Should().BeSameAs(updated);
		_events.Received(1)
			.Publish(Arg.Is<Event>(e => e is SettingsChanged && ((SettingsChanged)e).Setting == updated));
	}

	/// <summary>A refused update is returned as it is and announces nothing.</summary>
	[Fact]
	public async Task Handle_UpdateSettingsRefused_PublishesNothing()
	{
		var problem = new SettingProblem.OutOfRange(["Performance.MaxConcurrentWorksheets"]);
		_settings.Update(Arg.Any<SettingPatch>(), Arg.Any<Action<Setting>>())
			.Returns(Task.FromResult<Result<Setting>>(problem));

		var result = await new UpdateSettingsHandler(_settings, _events)
			.Handle(new UpdateSettings(new SettingPatch()), Ct);

		result.Problem.Should().BeSameAs(problem);
		_events.DidNotReceive().Publish(Arg.Any<Event>());
	}

	/// <summary>The defaults are returned without touching the settings in effect.</summary>
	[Fact]
	public async Task Handle_GetDefaultSettings_ReturnsDefaults()
	{
		(await new GetDefaultSettingsHandler().Handle(new GetDefaultSettings(), Ct)).Should().Be(new Setting());
	}
}
