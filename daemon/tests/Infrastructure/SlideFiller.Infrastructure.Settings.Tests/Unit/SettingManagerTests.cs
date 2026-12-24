/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Settings.Tests
 * File: SettingManagerTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SlideFiller.Domain.Settings;
using SlideFiller.Infrastructure.Settings.Services;
using Xunit;

namespace SlideFiller.Infrastructure.Settings.Tests.Unit;

/// <summary>
///     Unit tests for <see cref="SettingManager" />, verifying loading and changing with real
///     JSON round-tripping to disk. Each test runs in
///     isolation against a unique temp file path (via the test-only <c>filePath</c> constructor
///     override), never touching the real user settings file.
/// </summary>
public sealed class SettingManagerTests : IDisposable
{
	private static readonly Setting DefaultSetting = new();
	private readonly ILogger<SettingManager> _logger = NullLogger<SettingManager>.Instance;
	private readonly SettingManager _manager;
	private readonly string _testFilePath;

	/// <summary>
	///     Initializes a new <see cref="SettingManager" /> pointed at a unique temp file so tests
	///     never collide with each other or with the real settings file.
	/// </summary>
	public SettingManagerTests()
	{
		_testFilePath = Path.Combine(Path.GetTempPath(), $"SlideFillerSettingsTest_{Guid.NewGuid():N}.json");
		_manager = new SettingManager(_logger, _testFilePath);
	}

	/// <summary>Deletes the temp settings file created by the test, if any.</summary>
	public void Dispose()
	{
		if (File.Exists(_testFilePath))
			File.Delete(_testFilePath);
		if (Directory.Exists(_testFilePath + ".tmp"))
			Directory.Delete(_testFilePath + ".tmp");
	}

	#region Update

	private static SettingPatch Jobs(long count)
	{
		return new SettingPatch { Performance = new SettingPatch.PerformancePatch { MaxConcurrentWorksheets = count } };
	}

	private static SettingPatch Password(string password)
	{
		return new SettingPatch
		{
			Network = new SettingPatch.NetworkPatch { Proxy = new SettingPatch.ProxyPatch { Password = password } }
		};
	}

	private async Task<Setting> Reload()
	{
		var reader = new SettingManager(_logger, _testFilePath);
		await reader.Load();
		return reader.Current;
	}

	/// <summary>A change is in effect, on disk, and reported.</summary>
	[Fact]
	public async Task Update_ValidPatch_StoresAndReports()
	{
		var reported = new List<Setting>();

		var result = await _manager.Update(Jobs(7), reported.Add);

		result.Value.Should().Be(_manager.Current);
		_manager.Current.Performance.MaxConcurrentWorksheets.Should().Be(7u);
		(await Reload()).Should().Be(_manager.Current);
		reported.Should().Equal(_manager.Current);
		File.Exists(_testFilePath + ".tmp").Should().BeFalse();
	}

	/// <summary>A refused change stores and reports nothing.</summary>
	[Fact]
	public async Task Update_OutOfRange_ChangesNothing()
	{
		await _manager.Update(Jobs(7));
		var reported = new List<Setting>();

		var result = await _manager.Update(Jobs(0), reported.Add);

		result.Problem.Should().BeOfType<SettingProblem.OutOfRange>();
		_manager.Current.Performance.MaxConcurrentWorksheets.Should().Be(7u);
		(await Reload()).Should().Be(_manager.Current);
		reported.Should().BeEmpty();
	}

	/// <summary>A change to the values already in effect stores nothing.</summary>
	[Fact]
	public async Task Update_NothingDifferent_ReportsNothing()
	{
		var reported = new List<Setting>();

		var result = await _manager.Update(new SettingPatch(), reported.Add);

		result.Value.Should().Be(DefaultSetting);
		reported.Should().BeEmpty();
		File.Exists(_testFilePath).Should().BeFalse();
	}

	/// <summary>Changes of different fields made at the same time are all kept, and reported in their order.</summary>
	[Fact]
	public async Task Update_ConcurrentFields_KeepsBoth()
	{
		var reported = new List<Setting>();

		await Task.WhenAll(
			Task.Run(() => _manager.Update(Jobs(7), reported.Add), TestContext.Current.CancellationToken),
			Task.Run(() => _manager.Update(Password("secret"), reported.Add), TestContext.Current.CancellationToken));

		var stored = await Reload();
		stored.Performance.MaxConcurrentWorksheets.Should().Be(7u);
		stored.Network.Proxy.Password.Should().Be("secret");
		reported.Should().HaveCount(2);
		reported[^1].Should().Be(stored);
	}

	/// <summary>When the file cannot be written, the settings in effect stay those of the file.</summary>
	[Fact]
	public async Task Update_SaveFails_KeepsCurrentAndFile()
	{
		await _manager.Update(Jobs(7));
		Directory.CreateDirectory(_testFilePath + ".tmp");
		var reported = new List<Setting>();

		var update = () => _manager.Update(Jobs(9), reported.Add);

		await update.Should().ThrowAsync<Exception>();
		_manager.Current.Performance.MaxConcurrentWorksheets.Should().Be(7u);
		(await Reload()).Should().Be(_manager.Current);
		reported.Should().BeEmpty();
	}

	#endregion

	#region Load

	/// <summary>
	///     Verifies that <see cref="SettingManager.Load" /> returns <see langword="false" /> when the settings
	///     file does not exist on disk, leaves <see cref="SettingManager.Current" /> at its default value, and
	///     creates the file on disk with those defaults.
	/// </summary>
	[Fact]
	public async Task Load_SettingsFileNotFound_ReturnsFalseAndCreatesDefaultFile()
	{
		// File does not exist at _testFilePath

		var result = await _manager.Load();

		result.Should().BeFalse();
		_manager.Current.Should().Be(DefaultSetting);
		File.Exists(_testFilePath).Should().BeTrue();
	}

	/// <summary>
	///     Verifies that <see cref="SettingManager.Load" /> returns <see langword="true" /> when the settings file
	///     exists, deserializes its JSON content, and updates <see cref="SettingManager.Current" />.
	/// </summary>
	[Fact]
	public async Task Load_SettingsFilePresent_ReturnsTrueAndUpdatesCurrent()
	{
		var writer = new SettingManager(_logger, _testFilePath);
		await writer.Update(Jobs(99));

		var result = await _manager.Load();

		result.Should().BeTrue();
		_manager.Current.Performance.MaxConcurrentWorksheets.Should().Be(99u);
	}

	/// <summary>A settings file written before <c>MaxBytesPerSecond</c> existed still loads, with no limit.</summary>
	[Fact]
	public async Task Load_FileWithoutMaxBytesPerSecond_LoadsWithNoLimit()
	{
		await File.WriteAllTextAsync(_testFilePath, "{\"Application\":{\"Network\":{\"MaxDownloadBytes\":1234}}}",
			TestContext.Current.CancellationToken);

		var result = await _manager.Load();

		result.Should().BeTrue();
		_manager.Current.Network.MaxDownloadBytes.Should().Be(1234u);
		_manager.Current.Network.MaxBytesPerSecond.Should().Be(0u);
	}

	#endregion
}