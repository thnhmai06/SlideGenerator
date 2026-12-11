/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Workflows.Tests
 * File: WorkflowIdTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideGenerator.Domain.Workflows.Workflows;
using Xunit;

namespace SlideGenerator.Domain.Workflows.Tests.Unit;

/// <summary>Tests of <see cref="WorkflowId" />.</summary>
public sealed class WorkflowIdTests
{
	/// <summary>Two new ids differ and carry a version 7 GUID.</summary>
	[Fact]
	public void New_TwoCalls_ReturnDistinctVersion7Ids()
	{
		var first = WorkflowId.New();
		var second = WorkflowId.New();

		first.Should().NotBe(second);
		first.Value.Version.Should().Be(7);
	}
}
