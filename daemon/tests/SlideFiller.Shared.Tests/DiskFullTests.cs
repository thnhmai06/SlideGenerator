/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Shared.Tests
 * File: DiskFullTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using Xunit;

namespace SlideFiller.Shared.Tests;

/// <summary>Which failures of a write mean that the disk is full.</summary>
public sealed class DiskFullTests
{
	/// <summary>What .NET throws for a full device is taken for a full disk.</summary>
	[Fact]
	public void Caused_WriteToAFullDevice_IsTrue()
	{
		if (!File.Exists("/dev/full")) Assert.Skip("no /dev/full on this system");

		var write = () =>
		{
			using var file = new FileStream("/dev/full", FileMode.Open, FileAccess.Write);
			file.Write([1]);
			file.Flush();
		};

		var error = write.Should().Throw<IOException>().Which;
		DiskFullProblem.Caused(error).Should().BeTrue();
	}

	/// <summary>Another failure of a write is not a full disk.</summary>
	[Fact]
	public void Caused_AnotherError_IsFalse()
	{
		DiskFullProblem.Caused(new FileNotFoundException()).Should().BeFalse();
		DiskFullProblem.Caused(new InvalidOperationException()).Should().BeFalse();
	}
}
