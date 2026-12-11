/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Workflows.Tests
 * File: JobTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideGenerator.Domain.Workflows.Jobs;
using Xunit;

namespace SlideGenerator.Domain.Workflows.Tests.Unit;

/// <summary>Unit tests for the progress a <see cref="Job{TState}" /> derives from its state.</summary>
public sealed class JobTests
{
	/// <summary>With a describe function, the progress is that function applied to the state.</summary>
	[Fact]
	public void Describe_WithFunction_ReflectsState()
	{
		var job = new Job<int>("k", state => new JobProgress("phase", state, 10, null));

		job.Describe(4).Should().Be(new JobProgress("phase", 4, 10, null));
	}

	/// <summary>The job's progress is derived from its current state.</summary>
	[Fact]
	public void Progress_WithFunction_DescribesCurrentState()
	{
		var job = new Job<int>("k", state => new JobProgress("phase", state, 10, null)) { State = 7 };

		job.Progress.Should().Be(new JobProgress("phase", 7, 10, null));
	}

	/// <summary>Without a describe function the job reports nothing, whatever its state.</summary>
	[Fact]
	public void Progress_WithoutFunction_IsNone()
	{
		var job = new Job<int>("k");

		job.Progress.Should().Be(JobProgress.None);
		job.Describe(9).Should().Be(JobProgress.None);
	}
}
