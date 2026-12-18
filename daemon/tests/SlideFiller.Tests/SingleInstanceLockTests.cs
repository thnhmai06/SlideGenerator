/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Tests
 * File: SingleInstanceLockTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using Xunit;

namespace SlideFiller.Tests;

/// <summary>
///     Behavioral tests for <see cref="SingleInstanceLock" />: a second instance must be rejected while the first
///     holds the lock, and disposing must release the lock and remove the PID file.
/// </summary>
public sealed class SingleInstanceLockTests : IDisposable
{
	private readonly string _folder = Path.Combine(Path.GetTempPath(), $"sg-lock-{Guid.NewGuid():N}");

	/// <inheritdoc />
	public void Dispose()
	{
		if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
	}

	private SingleInstanceLock Create(string name = "a")
	{
		return new SingleInstanceLock(Path.Combine(_folder, "test.lock"), Path.Combine(_folder, $"{name}.pid"));
	}

	/// <summary>
	///     A fresh lock with no competing instance must acquire successfully and report its PID.
	/// </summary>
	[Fact]
	public void TryAcquire_NoCompetingInstance_AcquiresAndReportsPid()
	{
		using var first = Create();

		first.TryAcquire().Should().BeTrue();

		first.ReadPid().Should().Be(Environment.ProcessId);
	}

	/// <summary>
	///     A second lock on the same file must fail while the first is held, and must see the first one's PID.
	/// </summary>
	[Fact]
	public void TryAcquire_SecondInstance_IsRejected()
	{
		using var first = Create();
		using var second = Create();
		first.TryAcquire().Should().BeTrue();

		second.TryAcquire().Should().BeFalse();

		second.ReadPid().Should().Be(Environment.ProcessId);
	}

	/// <summary>
	///     A rejected instance that is disposed must leave the owner's PID file alone.
	/// </summary>
	[Fact]
	public void Dispose_RejectedInstance_KeepsOwnerPidFile()
	{
		using var first = Create();
		first.TryAcquire().Should().BeTrue();
		Create().Dispose();

		first.ReadPid().Should().Be(Environment.ProcessId);
	}

	/// <summary>
	///     After <see cref="SingleInstanceLock.Dispose" /> the lock must be free again, the PID file removed and
	///     the lock file kept.
	/// </summary>
	[Fact]
	public void Dispose_ReleasesLockAndRemovesPidFile()
	{
		var first = Create();
		first.TryAcquire().Should().BeTrue();

		first.Dispose();

		File.Exists(Path.Combine(_folder, "a.pid")).Should().BeFalse();
		File.Exists(Path.Combine(_folder, "test.lock")).Should().BeTrue();
		using var second = Create();
		second.TryAcquire().Should().BeTrue();
	}

	/// <summary>
	///     The daemon's <c>Main</c> is async, so the lock is often disposed on another thread than the one that
	///     took it; that must release it without throwing.
	/// </summary>
	[Fact]
	public async Task Dispose_OnAnotherThread_ReleasesLock()
	{
		var first = Create();
		first.TryAcquire().Should().BeTrue();

		await Task.Run(first.Dispose);

		using var second = Create();
		second.TryAcquire().Should().BeTrue();
	}
}