/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Settings.Tests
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
using SlideGenerator.Application.Settings.Handlers;
using SlideGenerator.Application.Settings.Messages;
using SlideGenerator.Application.Settings.Ports;
using SlideGenerator.Application.Workflows.Messages;
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Domain.Settings;
using Xunit;

namespace SlideGenerator.Application.Settings.Tests;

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

	/// <summary>An update is applied through the manager and announced with the settings now in effect.</summary>
	[Fact]
	public async Task Handle_UpdateSettings_AppliesAndPublishesSettingsChanged()
	{
		var updated = new Setting();
		_settings.Current.Returns(updated);

		await new UpdateSettingsHandler(_settings, _events).Handle(new UpdateSettings(updated), Ct);

		await _settings.Received(1).Update(updated);
		_events.Received(1)
			.Publish(Arg.Is<Event>(e => e is SettingsChanged && ((SettingsChanged)e).Setting == updated));
	}

	/// <summary>A reset restores defaults, announces them and returns them.</summary>
	[Fact]
	public async Task Handle_ResetSettings_ResetsPublishesAndReturnsDefaults()
	{
		var defaults = new Setting();
		_settings.Current.Returns(defaults);

		var result = await new ResetSettingsHandler(_settings, _events).Handle(new ResetSettings(), Ct);

		await _settings.Received(1).ResetToDefaults();
		result.Should().BeSameAs(defaults);
		_events.Received(1).Publish(Arg.Is<Event>(e => e is SettingsChanged));
	}
}