/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Cloud.Tests
 * File: TestJsonLoader.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.Json;
using SlideGenerator.Infrastructure.Cloud.Tests.Integration.Models;

namespace SlideGenerator.Infrastructure.Cloud.Tests.Helpers;

/// <summary>Loads <see cref="TestCase" /> records from a JSON file.</summary>
internal static class TestJsonLoader
{
	/// <summary>
	///     Reads all rows from <paramref name="jsonFileName" /> located in the test output directory
	///     and returns them as a read-only list of <see cref="TestCase" /> instances.
	/// </summary>
	/// <param name="jsonFileName">File name relative to <see cref="AppContext.BaseDirectory" />.</param>
	public static IReadOnlyList<TestCase> Load(string jsonFileName)
	{
		var path = Path.Combine(AppContext.BaseDirectory, jsonFileName);
		return JsonSerializer.Deserialize<List<TestCase>>(File.ReadAllText(path))!;
	}
}