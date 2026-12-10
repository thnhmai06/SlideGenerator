/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Cloud.Tests
 * File: CloudResolverIntegrationTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Cloud.Services;
using SlideGenerator.Shared;
using SlideGenerator.Infrastructure.Cloud.Services;
using SlideGenerator.Infrastructure.Cloud.Tests.Helpers;
using FluentAssertions;
using SlideGenerator.Infrastructure.Cloud.Services;
using SlideGenerator.Infrastructure.Cloud.Tests.Helpers;
using SlideGenerator.Infrastructure.Cloud.Tests.Integration.Models;
using Xunit;

namespace SlideGenerator.Infrastructure.Cloud.Tests.Integration;

/// <summary>
///     Integration tests that drive the full inspect pipeline against live URLs
///     defined in <c>Testcases.csv</c>.  Each test row represents one real-world scenario and
///     asserts whether <see cref="CloudClient.InspectAsync" /> correctly identifies the resource
///     as a downloadable image after cloud module resolution.
/// </summary>
/// <remarks>
///     These tests require an active internet connection and may be slow or flaky under
///     network constraints.  Filter them out for fast feedback loops with:
///     <code>dotnet test --filter "Category!=Integration"</code>
/// </remarks>
[Trait("Category", "Integration")]
public sealed class CloudResolverIntegrationTests
{
	private static readonly HttpClient SharedHttpClient = new(new HttpClientHandler { AllowAutoRedirect = true });
	private static readonly CloudClient Client = new([new GoogleDriveResolver()], new DiskFileStore());

	/// <summary>Loads all test cases from <c>Testcases.csv</c>.</summary>
	public static TheoryData<TestCase> LoadCases()
	{
		var data = new TheoryData<TestCase>();
		foreach (var tc in TestCsvLoader.Load(Path.Combine("fixtures", "data", "Data.csv")))
			data.Add(tc);
		return data;
	}

	/// <summary>
	///     Verifies that <see cref="CloudClient.InspectAsync" /> produces a result that matches
	///     the <c>ShouldDownload</c> expectation from the CSV for each test case.
	///     Cloud module resolution is performed automatically inside <c>InspectAsync</c>.
	/// </summary>
	[Theory]
	[MemberData(nameof(LoadCases))]
	public async Task Inspect_MatchesShouldDownload(TestCase tc)
	{
		var uri = UriParsing.TryCreateUri(tc.Url);
		var info = uri is not null
			? await Client.InspectAsync(uri, SharedHttpClient, TestContext.Current.CancellationToken)
			: null;

		var actual = info?.IsImage() ?? false;
		actual.Should().Be(tc.ShouldDownload, tc.ToString());
	}
}