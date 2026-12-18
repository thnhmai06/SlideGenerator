/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Cloud.Tests
 * File: CloudResolverIntegrationTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideFiller.Application.Cloud.Services;
using SlideFiller.Infrastructure.Cloud.Services;
using SlideFiller.Infrastructure.Cloud.Tests.Helpers;
using SlideFiller.Infrastructure.Cloud.Tests.Integration.Models;
using Xunit;

namespace SlideFiller.Infrastructure.Cloud.Tests.Integration;

/// <summary>
///     Integration tests that drive the full inspect pipeline against live URLs
///     defined in <c>Data.json</c>.  Each test row represents one real-world scenario and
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

	private static readonly CloudClient Client = new([new GoogleDriveResolver()], new DiskFileStore(),
		new BandwidthLimiter(TimeProvider.System));

	/// <summary>Loads all test cases from <c>Data.json</c>.</summary>
	public static TheoryData<TestCase> LoadCases()
	{
		var data = new TheoryData<TestCase>();
		foreach (var tc in TestJsonLoader.Load(Path.Combine("fixtures", "data", "Data.json")))
			data.Add(tc);
		return data;
	}

	/// <summary>
	///     Verifies that <see cref="CloudClient.InspectAsync" /> produces a result that matches
	///     the <c>ShouldDownload</c> expectation from the JSON for each test case.
	///     Cloud module resolution is performed automatically inside <c>InspectAsync</c>.
	/// </summary>
	[Theory]
	[MemberData(nameof(LoadCases))]
	public async Task Inspect_MatchesShouldDownload(TestCase tc)
	{
		var uri = ParseUri(tc.Url);
		if (uri is not null && !await IsReachableAsync(uri))
			Assert.Skip($"{uri.Host} is unreachable from this machine.");

		var actual = false;
		try
		{
			if (uri is not null)
				actual = (await Client.InspectAsync(uri, SharedHttpClient, TestContext.Current.CancellationToken))
					.IsImage();
		}
		catch (HttpRequestException)
		{
			// A link that answers with a failure is not downloadable.
		}

		actual.Should().Be(tc.ShouldDownload, tc.ToString());
	}

	/// <summary>Parses a test URL, assuming <c>https</c> when it has no scheme.</summary>
	private static Uri? ParseUri(string url)
	{
		url = url.Trim();
		if (!url.Contains("://")) url = "https://" + url;
		return Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri : null;
	}

	/// <summary>Probes <paramref name="uri" /> so a network outage skips the case instead of failing it.</summary>
	private static async Task<bool> IsReachableAsync(Uri uri)
	{
		using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
		cts.CancelAfter(TimeSpan.FromSeconds(5));
		try
		{
			using var response =
				await SharedHttpClient.SendAsync(new HttpRequestMessage(HttpMethod.Head, uri), cts.Token);
			return true;
		}
		catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
		{
			TestContext.Current.CancellationToken.ThrowIfCancellationRequested();
			return false;
		}
	}
}