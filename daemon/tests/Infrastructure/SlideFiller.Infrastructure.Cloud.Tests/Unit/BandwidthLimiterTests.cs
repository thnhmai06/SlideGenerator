/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Cloud.Tests
 * File: BandwidthLimiterTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Collections.Immutable;
using Microsoft.Extensions.Logging;

using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using SlideFiller.Application.Cloud.Services;
using Xunit;

namespace SlideFiller.Infrastructure.Cloud.Tests.Unit;

/// <summary>Unit tests for <see cref="BandwidthLimiter" />, run on a fake clock.</summary>
public sealed class BandwidthLimiterTests
{
	private readonly FakeTimeProvider _time = new();
	private readonly BandwidthLimiter _sut;

	/// <summary>Creates the limiter on the fake clock.</summary>
	public BandwidthLimiterTests()
	{
		_sut = new BandwidthLimiter(_time);
	}

	/// <summary>Two downloads share one limit: the second waits for the time the first one's bytes take.</summary>
	[Fact]
	public async Task WaitAsync_TwoCallers_ShareTheLimit()
	{
		var first = _sut.WaitAsync(100, 100, TestContext.Current.CancellationToken);
		var second = _sut.WaitAsync(100, 100, TestContext.Current.CancellationToken);

		first.IsCompleted.Should().BeTrue();
		second.IsCompleted.Should().BeFalse();
		_time.Advance(TimeSpan.FromMilliseconds(900));
		second.IsCompleted.Should().BeFalse();
		_time.Advance(TimeSpan.FromMilliseconds(100));
		await second;
	}

	/// <summary>A limit of 0 is no limit: nothing waits, however many bytes.</summary>
	[Fact]
	public void WaitAsync_LimitZero_NeverWaits()
	{
		_sut.WaitAsync(int.MaxValue, 0, TestContext.Current.CancellationToken).IsCompleted.Should().BeTrue();
		_sut.WaitAsync(int.MaxValue, 0, TestContext.Current.CancellationToken).IsCompleted.Should().BeTrue();
	}

	/// <summary>A limit changed while downloads run applies to the next call, also when it removes the limit.</summary>
	[Fact]
	public async Task WaitAsync_LimitChanges_AppliesToTheNextCall()
	{
		await _sut.WaitAsync(100, 100, TestContext.Current.CancellationToken);
		_time.Advance(TimeSpan.FromSeconds(1));
		await _sut.WaitAsync(1000, 1000, TestContext.Current.CancellationToken);

		var raised = _sut.WaitAsync(1000, 1000, TestContext.Current.CancellationToken);
		raised.IsCompleted.Should().BeFalse();
		_time.Advance(TimeSpan.FromSeconds(1));
		await raised;

		_sut.WaitAsync(1000, 0, TestContext.Current.CancellationToken).IsCompleted.Should().BeTrue();
	}

	/// <summary>A caller that is waiting stops at once when it is cancelled.</summary>
	[Fact]
	public async Task WaitAsync_CancelledWhileWaiting_Throws()
	{
		using var cts = new CancellationTokenSource();
		await _sut.WaitAsync(100, 100, cts.Token);
		var waiting = _sut.WaitAsync(100, 100, cts.Token).AsTask();

		await cts.CancelAsync();

		await waiting.Invoking(t => t).Should().ThrowAsync<OperationCanceledException>();
	}
}
