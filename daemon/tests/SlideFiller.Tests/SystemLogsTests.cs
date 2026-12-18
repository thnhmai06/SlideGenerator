/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Tests
 * File: SystemLogsTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Serilog.Events;
using Xunit;

namespace SlideFiller.Tests;

/// <summary>The log files of the daemon's runs and the level they are written at.</summary>
public sealed class SystemLogsTests : IDisposable
{
	private readonly string _folder = Path.Combine(Path.GetTempPath(), $"sg-system-logs-{Guid.NewGuid():N}");

	/// <inheritdoc />
	public void Dispose()
	{
		if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
	}

	/// <summary>The newest twenty files stay, the file of this run among them, and other files are left alone.</summary>
	[Fact]
	public void Prune_MoreThanTwentyFiles_KeepsTheNewestTwentyAndTheCurrentOne()
	{
		Directory.CreateDirectory(_folder);
		var names = Enumerable.Range(1, 25).Select(i => $"2026-01-{i:00}_10-00-00.log").ToList();
		foreach (var name in names) File.WriteAllText(Path.Combine(_folder, name), "");
		File.WriteAllText(Path.Combine(_folder, "notes.txt"), "");
		var current = Path.Combine(_folder, names[2]);

		SystemLogs.Prune(_folder, current, SystemLogs.Kept);

		var left = Directory.GetFiles(_folder, "*.log").Select(Path.GetFileName).Order().ToList();
		left.Should().HaveCount(SystemLogs.Kept)
			.And.Contain(names[2], "the log of this run is never deleted")
			.And.Contain(names.Skip(7))
			.And.NotContain(names[0]);
		File.Exists(Path.Combine(_folder, "notes.txt")).Should().BeTrue();
	}

	/// <summary>Fewer files than the limit, or no folder content, delete nothing.</summary>
	[Fact]
	public void Prune_FewFiles_DeletesNothing()
	{
		Directory.CreateDirectory(_folder);
		foreach (var i in Enumerable.Range(1, 3)) File.WriteAllText(Path.Combine(_folder, $"{i}.log"), "");

		SystemLogs.Prune(_folder, Path.Combine(_folder, "3.log"), SystemLogs.Kept);

		Directory.GetFiles(_folder).Should().HaveCount(3);
	}

	/// <summary>The shipped settings write the daemon's log at Information, for the file and the clients alike.</summary>
	[Fact]
	public void Settings_SystemLogLevel_IsInformation()
	{
		var configuration = new ConfigurationBuilder()
			.AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json")).Build();

		configuration.GetValue("Logging:System:MinimumLevel", LogEventLevel.Debug).Should()
			.Be(LogEventLevel.Information);
	}
}