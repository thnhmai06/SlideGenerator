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

	private SingleInstanceLock Create()
	{
		return new SingleInstanceLock(Path.Combine(_folder, "test.lock"));
	}

	/// <summary>A fresh lock with no competing instance must acquire successfully.</summary>
	[Fact]
	public void TryAcquire_NoCompetingInstance_Acquires()
	{
		using var first = Create();

		first.TryAcquire().Should().BeTrue();
	}

	/// <summary>A second lock on the same file must fail while the first is held, also after it was disposed.</summary>
	[Fact]
	public void TryAcquire_SecondInstance_IsRejected()
	{
		using var first = Create();
		first.TryAcquire().Should().BeTrue();
		using (var second = Create())
		{
			second.TryAcquire().Should().BeFalse();
		}

		using var third = Create();
		third.TryAcquire().Should().BeFalse();
	}

	/// <summary>
	///     After <see cref="SingleInstanceLock.Dispose" /> the lock must be free again and the lock file kept.
	/// </summary>
	[Fact]
	public void Dispose_ReleasesLockAndKeepsTheFile()
	{
		var first = Create();
		first.TryAcquire().Should().BeTrue();

		first.Dispose();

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