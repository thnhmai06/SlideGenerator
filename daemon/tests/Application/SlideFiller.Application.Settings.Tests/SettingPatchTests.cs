/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Settings.Tests
 * File: SettingPatchTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideFiller.Domain.Settings;
using Xunit;

namespace SlideFiller.Application.Settings.Tests;

/// <summary>Tests of <see cref="Setting.Apply" />.</summary>
public sealed class SettingPatchTests
{
	/// <summary>Only the fields that are given change.</summary>
	[Fact]
	public void Apply_SomeFields_KeepsTheOthers()
	{
		var setting = new Setting
		{
			Network = new Setting.NetworkSetting
			{
				Proxy = new Setting.Proxy { Username = "kept" },
				MaxDownloadBytes = 10
			},
			Update = new Setting.UpdateSetting { AutoUpdate = false }
		};

		var result = setting.Apply(new SettingPatch
		{
			Network = new SettingPatch.NetworkPatch
			{
				Proxy = new SettingPatch.ProxyPatch { UseProxy = true },
				Retry = new SettingPatch.RetryPatch { Timeout = 7 }
			},
			Performance = new SettingPatch.PerformancePatch { MaxConcurrentWorksheets = 3 }
		});

		result.Value.Should().Be(setting with
		{
			Network = setting.Network with
			{
				Proxy = setting.Network.Proxy with { UseProxy = true },
				Retry = setting.Network.Retry with { Timeout = 7 }
			},
			Performance = new Setting.PerformanceSetting { MaxConcurrentWorksheets = 3 }
		});
	}

	/// <summary>Every other field reaches the setting too.</summary>
	[Fact]
	public void Apply_EveryField_SetsEveryField()
	{
		var result = new Setting().Apply(new SettingPatch
		{
			Network = new SettingPatch.NetworkPatch
			{
				Proxy = new SettingPatch.ProxyPatch
				{
					UseProxy = true, ProxyAddress = "a", Domain = "d", Username = "u", Password = "p"
				},
				Retry = new SettingPatch.RetryPatch { MaxRetries = 1, Timeout = 2, MaxRetryDelay = 3 },
				MaxDownloadBytes = 4,
				MaxBytesPerSecond = 5
			},
			Performance = new SettingPatch.PerformancePatch { MaxConcurrentWorksheets = 6 },
			Preview = new SettingPatch.PreviewPatch { FallbackFont = "f" },
			Update = new SettingPatch.UpdatePatch { AutoUpdate = false }
		});

		result.Value.Should().Be(new Setting
		{
			Network = new Setting.NetworkSetting
			{
				Proxy = new Setting.Proxy
				{
					UseProxy = true, ProxyAddress = "a", Domain = "d", Username = "u", Password = "p"
				},
				Retry = new Setting.RetrySetting { MaxRetries = 1, Timeout = 2, MaxRetryDelay = 3 },
				MaxDownloadBytes = 4,
				MaxBytesPerSecond = 5
			},
			Performance = new Setting.PerformanceSetting { MaxConcurrentWorksheets = 6 },
			Preview = new Setting.PreviewSetting { FallbackFont = "f" },
			Update = new Setting.UpdateSetting { AutoUpdate = false }
		});
	}

	/// <summary>Each number is refused just outside its range and accepted on both ends of it.</summary>
	[Theory]
	[InlineData("Performance.MaxConcurrentWorksheets", 1L, uint.MaxValue)]
	[InlineData("Network.Retry.Timeout", 1L, int.MaxValue)]
	[InlineData("Network.Retry.MaxRetries", 0L, int.MaxValue)]
	[InlineData("Network.Retry.MaxRetryDelay", 0L, int.MaxValue)]
	[InlineData("Network.MaxDownloadBytes", 0L, uint.MaxValue)]
	[InlineData("Network.MaxBytesPerSecond", 0L, uint.MaxValue)]
	public void Apply_Number_AcceptsOnlyItsRange(string field, long min, long max)
	{
		foreach (var accepted in new[] { min, max })
			new Setting().Apply(Patch(field, accepted)).Problem.Should().BeNull();

		foreach (var refused in new[] { min - 1, max + 1, long.MinValue, long.MaxValue })
			new Setting().Apply(Patch(field, refused)).Problem.Should()
				.BeOfType<SettingProblem.OutOfRange>().Which.Fields.Should().Equal(field);
	}

	/// <summary>One refusal names every bad field and gives no setting.</summary>
	[Fact]
	public void Apply_SeveralBadFields_NamesAll()
	{
		var result = new Setting().Apply(new SettingPatch
		{
			Network = new SettingPatch.NetworkPatch { MaxDownloadBytes = -1 },
			Performance = new SettingPatch.PerformancePatch { MaxConcurrentWorksheets = 0 }
		});

		result.Value.Should().BeNull();
		result.Problem.Should().BeOfType<SettingProblem.OutOfRange>().Which.Fields.Should()
			.BeEquivalentTo("Network.MaxDownloadBytes", "Performance.MaxConcurrentWorksheets");
	}

	private static SettingPatch Patch(string field, long value)
	{
		var network = new SettingPatch.NetworkPatch();
		var retry = new SettingPatch.RetryPatch();
		return field switch
		{
			"Performance.MaxConcurrentWorksheets" => new SettingPatch
				{ Performance = new SettingPatch.PerformancePatch { MaxConcurrentWorksheets = value } },
			"Network.Retry.Timeout" => new SettingPatch { Network = network with { Retry = retry with { Timeout = value } } },
			"Network.Retry.MaxRetries" => new SettingPatch
				{ Network = network with { Retry = retry with { MaxRetries = value } } },
			"Network.Retry.MaxRetryDelay" => new SettingPatch
				{ Network = network with { Retry = retry with { MaxRetryDelay = value } } },
			"Network.MaxDownloadBytes" => new SettingPatch { Network = network with { MaxDownloadBytes = value } },
			"Network.MaxBytesPerSecond" => new SettingPatch { Network = network with { MaxBytesPerSecond = value } },
			_ => throw new ArgumentOutOfRangeException(nameof(field), field, null)
		};
	}
}
