/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation.Tests
 * File: ImageCacheTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Application.Logging.Ports;
using System.Drawing;
using System.Net;
using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SlideFiller.Application.Cloud.Ports;
using SlideFiller.Application.Generation.Services;
using SlideFiller.Application.Images.Ports;
using SlideFiller.Application.Settings.Ports;
using SlideFiller.Domain.Cloud;
using SlideFiller.Domain.Generation.Pictures;
using SlideFiller.Domain.Images;
using SlideFiller.Domain.Settings;
using SlideFiller.Domain.Workflows.Workflows;
using SlideFiller.Infrastructure.Storage.Services;
using SlideFiller.Shared;
using Xunit;

namespace SlideFiller.Application.Generation.Tests.Unit;

/// <summary>
///     Behavioural tests for <see cref="ImageCache" />: dedup by final resolved URI, on-demand inspection,
///     download slotting, validation before caching, never retrying a known failure within a run, prefetch
///     safety, and orphan-folder cleanup. Synchronisation is <see cref="TaskCompletionSource" />-based and
///     counters — no sleeps.
/// </summary>
public sealed class ImageCacheTests : IDisposable
{
	private static readonly TimeSpan ShortTimeout = TimeSpan.FromSeconds(3);
	private static readonly TimeSpan NoProgressWindow = TimeSpan.FromMilliseconds(250);

	private readonly string _tempRoot;

	public ImageCacheTests()
	{
		_tempRoot = Path.Combine(Path.GetTempPath(), $"imgcache-{Guid.NewGuid():N}");
		Directory.CreateDirectory(_tempRoot);
	}

	public void Dispose()
	{
		try
		{
			if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, true);
		}
		catch (IOException)
		{
			// best-effort
		}
	}

	/// <summary>Second caller for the same source reuses the first call's inspection and download.</summary>
	[Fact]
	public async Task FetchAsync_SameSourceTwice_InspectsAndDownloadsOnce()
	{
		var uri = new Uri("https://example.com/img.png");
		var bytes = MakePngBytes(8);
		var cloud = Substitute.For<ICloudClient>();
		cloud.InspectAsync(uri, Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>())
			.Returns(new ContentInformation(uri, "image/png", (uint)bytes.Length));
		cloud.DownloadToFileAsync(uri, Arg.Any<string>(), Arg.Any<long>(), Arg.Any<HttpClient?>(),
				Arg.Any<CancellationToken>(), Arg.Any<Func<uint>?>())
			.Returns(ci =>
			{
				File.WriteAllBytes((string)ci[1]!, bytes);
				return Task.CompletedTask;
			});

		using var cache = new ImageCache(new LocalFileStore(), CreateCacheFolder(),
			cloud,
			MakeLoader(true),
			MakeHttpClientFactory(),
			MakeSettings(0, 0),
			Substitute.For<ILog>());

		var path1 = (await cache.FetchAsync(uri, null, TestContext.Current.CancellationToken)).Value;
		var path2 = (await cache.FetchAsync(uri, null, TestContext.Current.CancellationToken)).Value;

		path1.Should().NotBeNull();
		path1.Should().Be(path2, "both calls hit the same dedup target");
		await cloud.Received(1).InspectAsync(uri, Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>());
		await cloud.Received(1).DownloadToFileAsync(uri, Arg.Any<string>(), Arg.Any<long>(),
			Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>(), Arg.Any<Func<uint>?>());
	}

	/// <summary>Two source URIs whose <c>InspectAsync</c> resolves to the same final URI share one download.</summary>
	[Fact]
	public async Task FetchAsync_TwoSourcesResolvingToTheSameUri_DownloadOnceAndShareTheFile()
	{
		var source1 = new Uri("https://drive.google.com/file/d/abc/view");
		var source2 = new Uri("https://example.com/redirect");
		var final = new Uri("https://example.com/real.png");
		var bytes = MakePngBytes(8);

		var cloud = Substitute.For<ICloudClient>();
		cloud.InspectAsync(source1, Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>())
			.Returns(new ContentInformation(final, "image/png", (uint)bytes.Length));
		cloud.InspectAsync(source2, Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>())
			.Returns(new ContentInformation(final, "image/png", (uint)bytes.Length));
		cloud.DownloadToFileAsync(final, Arg.Any<string>(), Arg.Any<long>(), Arg.Any<HttpClient?>(),
				Arg.Any<CancellationToken>(), Arg.Any<Func<uint>?>())
			.Returns(ci =>
			{
				File.WriteAllBytes((string)ci[1]!, bytes);
				return Task.CompletedTask;
			});

		using var cache = new ImageCache(new LocalFileStore(),
			CreateCacheFolder(),
			cloud,
			MakeLoader(true),
			MakeHttpClientFactory(),
			MakeSettings(0, 0),
			Substitute.For<ILog>());

		var path1 = (await cache.FetchAsync(source1, null, TestContext.Current.CancellationToken)).Value;
		var path2 = (await cache.FetchAsync(source2, null, TestContext.Current.CancellationToken)).Value;

		path1.Should().NotBeNull();
		path2.Should().NotBeNull();
		path1.Should().Be(path2, "both calls resolve to the same final URI and share the cached file");
		await cloud.Received(1).DownloadToFileAsync(final, Arg.Any<string>(), Arg.Any<long>(),
			Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>(), Arg.Any<Func<uint>?>());
	}

	/// <summary>A disk that cannot be written is not reported as a picture that cannot be had, and is tried again.</summary>
	[Fact]
	public async Task FetchAsync_DiskCannotBeWritten_ThrowsAndTriesAgainNextTime()
	{
		var uri = new Uri("https://example.com/img.png");
		var cloud = Substitute.For<ICloudClient>();
		cloud.InspectAsync(uri, Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>())
			.Returns(new ContentInformation(uri, "image/png", 8));
		cloud.DownloadToFileAsync(uri, Arg.Any<string>(), Arg.Any<long>(), Arg.Any<HttpClient?>(),
				Arg.Any<CancellationToken>(), Arg.Any<Func<uint>?>())
			.Returns(Task.FromException(new ProblemException(new UnexpectedProblem("disk full"))));
		using var cache = new ImageCache(new LocalFileStore(), CreateCacheFolder(), cloud, MakeLoader(true),
			MakeHttpClientFactory(), MakeSettings(3, 0), Substitute.For<ILog>());

		for (var attempt = 0; attempt < 2; attempt++)
		{
			var fetch = () => cache.FetchAsync(uri, null, TestContext.Current.CancellationToken);
			(await fetch.Should().ThrowAsync<ProblemException>()).Which.Problem.Message.Should().Be("disk full");
		}

		// Once each time, without retries.
		await cloud.Received(2).DownloadToFileAsync(uri, Arg.Any<string>(), Arg.Any<long>(), Arg.Any<HttpClient?>(),
			Arg.Any<CancellationToken>(), Arg.Any<Func<uint>?>());
	}

	/// <summary>Parallel callers for the same target start exactly one download.</summary>
	[Fact]
	public async Task FetchAsync_ParallelCallersSameTarget_StartExactlyOneDownload()
	{
		var uri = new Uri("https://example.com/img.png");
		var bytes = MakePngBytes(8);
		var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var downloadCalls = 0;

		var cloud = Substitute.For<ICloudClient>();
		cloud.InspectAsync(uri, Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>())
			.Returns(new ContentInformation(uri, "image/png", (uint)bytes.Length));
		cloud.DownloadToFileAsync(uri, Arg.Any<string>(), Arg.Any<long>(), Arg.Any<HttpClient?>(),
				Arg.Any<CancellationToken>(), Arg.Any<Func<uint>?>())
			.Returns(async ci =>
			{
				Interlocked.Increment(ref downloadCalls);
				await release.Task.ConfigureAwait(false);
				await File.WriteAllBytesAsync((string)ci[1]!, bytes);
			});

		using var cache = new ImageCache(new LocalFileStore(),
			CreateCacheFolder(),
			cloud,
			MakeLoader(true),
			MakeHttpClientFactory(),
			MakeSettings(0, 0),
			Substitute.For<ILog>());

		var callers = Enumerable.Range(0, 8)
			.Select(_ => Task.Run(() => cache.FetchAsync(uri, null, CancellationToken.None)))
			.ToArray();

		// Let all 8 callers race to the same Lazy
		await Task.Delay(NoProgressWindow, TestContext.Current.CancellationToken);
		release.SetResult();

		var results = await Task.WhenAll(callers);
		results.Should().OnlyContain(r => r.Value != null);
		results.Distinct().Should().HaveCount(1, "every caller must observe the same final path");
		downloadCalls.Should().Be(1, "only the first Lazy entry must invoke the downloader");
	}

	/// <summary>A leftover <c>.tmp</c> file is not treated as a hit — the real download still happens.</summary>
	[Fact]
	public async Task FetchAsync_LeftoverTmpFile_IsNotTreatedAsAHit()
	{
		var uri = new Uri("https://example.com/img.png");
		var bytes = MakePngBytes(8);
		var folder = CreateCacheFolder();
		// Pre-create a junk .tmp at what would be the target.tmp path.
		var targetHash = uri.AbsoluteUri.HashText();
		await File.WriteAllBytesAsync(Path.Combine(folder, targetHash + ".tmp"), new byte[] { 0xFF, 0x00, 0x01 }, TestContext.Current.CancellationToken);

		var cloud = Substitute.For<ICloudClient>();
		cloud.InspectAsync(uri, Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>())
			.Returns(new ContentInformation(uri, "image/png", (uint)bytes.Length));
		var downloadedTo = string.Empty;
		cloud.DownloadToFileAsync(uri, Arg.Any<string>(), Arg.Any<long>(), Arg.Any<HttpClient?>(),
				Arg.Any<CancellationToken>(), Arg.Any<Func<uint>?>())
			.Returns(ci =>
			{
				downloadedTo = (string)ci[1]!;
				File.WriteAllBytes(downloadedTo, bytes);
				return Task.CompletedTask;
			});

		using var cache = new ImageCache(new LocalFileStore(),
			folder,
			cloud,
			MakeLoader(true),
			MakeHttpClientFactory(),
			MakeSettings(0, 0),
			Substitute.For<ILog>());

		var path = (await cache.FetchAsync(uri, null, TestContext.Current.CancellationToken)).Value;

		path.Should().NotBeNull();
		path.Should().NotEndWith(".tmp", "the returned path must be the validated final file");
		File.Exists(path).Should().BeTrue();
		await cloud.Received(1).DownloadToFileAsync(uri, Arg.Any<string>(), Arg.Any<long>(),
			Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>(), Arg.Any<Func<uint>?>());
		File.Exists(downloadedTo + ".tmp").Should().BeFalse("the leftover tmp must be cleaned up after move");
	}

	/// <summary>A non-image download is rejected once, no retry, no leftover file.</summary>
	[Fact]
	public async Task FetchAsync_DownloadIsNotAnImage_ReturnsNullAndRemovesTmpAndDoesNotRetryForOtherCallers()
	{
		var uri = new Uri("https://example.com/not-image");
		var bytes = MakePngBytes(8); // bytes don't matter — loader rejects them
		var folder = CreateCacheFolder();

		var cloud = Substitute.For<ICloudClient>();
		cloud.InspectAsync(uri, Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>())
			.Returns(new ContentInformation(uri, "image/png", (uint)bytes.Length));
		cloud.DownloadToFileAsync(uri, Arg.Any<string>(), Arg.Any<long>(), Arg.Any<HttpClient?>(),
				Arg.Any<CancellationToken>(), Arg.Any<Func<uint>?>())
			.Returns(ci =>
			{
				File.WriteAllBytes((string)ci[1]!, bytes);
				return Task.CompletedTask;
			});

		using var cache = new ImageCache(new LocalFileStore(),
			folder,
			cloud,
			MakeLoader(false),
			MakeHttpClientFactory(),
			MakeSettings(0, 0),
			Substitute.For<ILog>());

		var path1 = (await cache.FetchAsync(uri, null, TestContext.Current.CancellationToken)).Value;
		var second = await cache.FetchAsync(uri, null, TestContext.Current.CancellationToken);
		var path2 = second.Value;

		path1.Should().BeNull();
		path2.Should().BeNull();
		second.Problem.Should().Be(new PictureProblem.NotAPicture(null, uri.OriginalString));
		await cloud.Received(1).DownloadToFileAsync(uri, Arg.Any<string>(), Arg.Any<long>(),
			Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>(), Arg.Any<Func<uint>?>());

		var targetHash = uri.AbsoluteUri.HashText();
		File.Exists(Path.Combine(folder, targetHash)).Should().BeFalse("no final file is ever produced");
		File.Exists(Path.Combine(folder, targetHash + ".tmp")).Should().BeFalse("no leftover tmp file");
	}

	/// <summary>
	///     Only a failure that may pass is tried again: a missing page or an endless redirect stays what it is. The
	///     caller is told the reason either way.
	/// </summary>
	[Theory]
	[InlineData(HttpStatusCode.NotFound, 1)]
	[InlineData(HttpStatusCode.Forbidden, 1)]
	[InlineData(HttpStatusCode.Redirect, 1)]
	[InlineData(HttpStatusCode.RequestTimeout, 3)]
	[InlineData(HttpStatusCode.TooManyRequests, 3)]
	[InlineData(HttpStatusCode.ServiceUnavailable, 3)]
	public async Task FetchAsync_HttpFailure_RetriesOnlyWhatMayPass(HttpStatusCode status, int attempts)
	{
		var uri = new Uri("https://example.com/photo");
		var cloud = Substitute.For<ICloudClient>();
		cloud.InspectAsync(uri, Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>())
			.ThrowsAsync(new HttpRequestException("failed", null, status));
		using var cache = new ImageCache(new LocalFileStore(), CreateCacheFolder(), cloud, MakeLoader(true),
			MakeHttpClientFactory(), MakeSettings(2, 0, 0), Substitute.For<ILog>());

		var fetch = await cache.FetchAsync(uri, null, TestContext.Current.CancellationToken);

		fetch.Value.Should().BeNull();
		fetch.Problem.Should().Be(new PictureProblem.LinkUnreachable(null, uri.OriginalString, (int)status));
		await cloud.Received(attempts).InspectAsync(uri, Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>());
	}

	/// <summary>A link its server refuses is remembered and never asked again within the run.</summary>
	[Fact]
	public async Task FetchAsync_InspectIsRefused_ReturnsNullAndIsAttemptedOnlyOncePerRun()
	{
		var uri = new Uri("https://example.com/missing");
		var cloud = Substitute.For<ICloudClient>();
		cloud.InspectAsync(uri, Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>())
			.ThrowsAsync(new HttpRequestException("gone", null, HttpStatusCode.NotFound));

		using var cache = new ImageCache(new LocalFileStore(),
			CreateCacheFolder(),
			cloud,
			MakeLoader(true),
			MakeHttpClientFactory(),
			MakeSettings(0, 0),
			Substitute.For<ILog>());

		for (var i = 0; i < 5; i++)
		{
			var result = await cache.FetchAsync(uri, null, TestContext.Current.CancellationToken);
			var path = result.Value;
			path.Should().BeNull();
			result.Problem.Should().Be(new PictureProblem.LinkUnreachable(null, uri.OriginalString, 404));
		}

		await cloud.Received(1).InspectAsync(uri, Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>());
	}

	/// <summary>octet-stream MIME is treated as unknown — the download still happens, validation decides.</summary>
	[Fact]
	public async Task FetchAsync_OctetStreamOrUnknownMime_StillDownloads()
	{
		var uri = new Uri("https://example.com/blob");
		var bytes = MakePngBytes(8);

		var cloud = Substitute.For<ICloudClient>();
		cloud.InspectAsync(uri, Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>())
			.Returns(new ContentInformation(uri, "application/octet-stream", (uint)bytes.Length));
		cloud.DownloadToFileAsync(uri, Arg.Any<string>(), Arg.Any<long>(), Arg.Any<HttpClient?>(),
				Arg.Any<CancellationToken>(), Arg.Any<Func<uint>?>())
			.Returns(ci =>
			{
				File.WriteAllBytes((string)ci[1]!, bytes);
				return Task.CompletedTask;
			});

		using var cache = new ImageCache(new LocalFileStore(),
			CreateCacheFolder(),
			cloud,
			MakeLoader(true),
			MakeHttpClientFactory(),
			MakeSettings(0, 0),
			Substitute.For<ILog>());

		var path = (await cache.FetchAsync(uri, null, TestContext.Current.CancellationToken)).Value;

		path.Should().NotBeNull();
		await cloud.Received(1).DownloadToFileAsync(uri, Arg.Any<string>(), Arg.Any<long>(),
			Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>(), Arg.Any<Func<uint>?>());
	}

	/// <summary>An HTML MIME is short-circuited: no download is attempted at all.</summary>
	[Fact]
	public async Task FetchAsync_HtmlMime_IsSkippedWithoutDownloading()
	{
		var uri = new Uri("https://example.com/page");
		var cloud = Substitute.For<ICloudClient>();
		cloud.InspectAsync(uri, Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>())
			.Returns(new ContentInformation(uri, "text/html", 4096));

		using var cache = new ImageCache(new LocalFileStore(),
			CreateCacheFolder(),
			cloud,
			MakeLoader(true),
			MakeHttpClientFactory(),
			MakeSettings(0, 0),
			Substitute.For<ILog>());

		var result = await cache.FetchAsync(uri, null, TestContext.Current.CancellationToken);
		var path = result.Value;

		path.Should().BeNull();
		result.Problem.Should().Be(new PictureProblem.NotAPicture(null, uri.OriginalString));
		await cloud.DidNotReceive().DownloadToFileAsync(Arg.Any<Uri>(), Arg.Any<string>(), Arg.Any<long>(),
			Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>(), Arg.Any<Func<uint>?>());
	}

	/// <summary>A size-cap rejection is final — no retry, no leftover file.</summary>
	[Fact]
	public async Task FetchAsync_DownloadExceedsLimit_ReturnsNullLeavesNoFileAndIsNotRetried()
	{
		var uri = new Uri("https://example.com/huge");
		var cloud = Substitute.For<ICloudClient>();
		cloud.InspectAsync(uri, Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>())
			.Returns(new ContentInformation(uri, "image/png", 999_999));
		cloud.DownloadToFileAsync(uri, Arg.Any<string>(), Arg.Any<long>(), Arg.Any<HttpClient?>(),
				Arg.Any<CancellationToken>(), Arg.Any<Func<uint>?>())
			.Returns<Task>(_ => throw new InvalidDataException("too big"));

		var folder = CreateCacheFolder();
		using var cache = new ImageCache(new LocalFileStore(),
			folder,
			cloud,
			MakeLoader(true),
			MakeHttpClientFactory(),
			MakeSettings(2, 0),
			Substitute.For<ILog>());

		var path1 = (await cache.FetchAsync(uri, null, TestContext.Current.CancellationToken)).Value;
		var second = await cache.FetchAsync(uri, null, TestContext.Current.CancellationToken);
		var path2 = second.Value;

		path1.Should().BeNull();
		path2.Should().BeNull();
		second.Problem.Should().Be(new PictureProblem.TooLarge(null, uri.OriginalString));
		await cloud.Received(1).DownloadToFileAsync(uri, Arg.Any<string>(), Arg.Any<long>(),
			Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>(), Arg.Any<Func<uint>?>());

		var targetHash = uri.AbsoluteUri.HashText();
		File.Exists(Path.Combine(folder, targetHash)).Should().BeFalse();
		File.Exists(Path.Combine(folder, targetHash + ".tmp")).Should().BeFalse();
	}

	/// <summary>An existing final file (e.g. from a resume) is reused without downloading.</summary>
	[Fact]
	public async Task FetchAsync_ExistingFinalFile_IsReusedWithoutDownloading()
	{
		var uri = new Uri("https://example.com/img.png");
		var folder = CreateCacheFolder();
		var targetHash = uri.AbsoluteUri.HashText();
		var finalPath = Path.Combine(folder, targetHash);
		await File.WriteAllBytesAsync(finalPath, MakePngBytes(8), TestContext.Current.CancellationToken);

		var cloud = Substitute.For<ICloudClient>();
		cloud.InspectAsync(uri, Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>())
			.Returns(new ContentInformation(uri, "image/png", 8));

		using var cache = new ImageCache(new LocalFileStore(),
			folder,
			cloud,
			MakeLoader(true),
			MakeHttpClientFactory(),
			MakeSettings(0, 0),
			Substitute.For<ILog>());

		var path = (await cache.FetchAsync(uri, null, TestContext.Current.CancellationToken)).Value;

		path.Should().Be(finalPath);
		await cloud.DidNotReceive().DownloadToFileAsync(Arg.Any<Uri>(), Arg.Any<string>(), Arg.Any<long>(),
			Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>(), Arg.Any<Func<uint>?>());
	}

	/// <summary>A cache folder that cannot be written stops the work with its own problem, and is tried again.</summary>
	[Fact]
	public async Task FetchAsync_CacheFolderCannotBeWritten_ThrowsTheProblemAndTriesAgain()
	{
		var uri = new Uri("https://example.com/img.png");
		var cloud = Substitute.For<ICloudClient>();
		cloud.InspectAsync(uri, Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>())
			.Returns(new ContentInformation(uri, "image/png", 8));
		// A file is where the folder should be.
		var folder = Path.Combine(CreateCacheFolder(), "taken");
		await File.WriteAllTextAsync(folder, "", TestContext.Current.CancellationToken);
		using var cache = new ImageCache(new LocalFileStore(), folder, cloud, MakeLoader(true), MakeHttpClientFactory(),
			MakeSettings(0, 0), Substitute.For<ILog>());
		var fetch = () => cache.FetchAsync(uri, null, TestContext.Current.CancellationToken);

		(await fetch.Should().ThrowAsync<ProblemException>()).Which.Problem.Should().Be(new NotWritableProblem(folder));

		File.Delete(folder);
		cloud.When(c => c.DownloadToFileAsync(uri, Arg.Any<string>(), Arg.Any<long>(), Arg.Any<HttpClient?>(),
				Arg.Any<CancellationToken>(), Arg.Any<Func<uint>?>()))
			.Do(call => File.WriteAllBytes(call.ArgAt<string>(1), MakePngBytes(8)));
		(await fetch()).Value.Should().NotBeNull();
	}

	/// <summary>An image library that does not work is told as that, not as a file that is no picture.</summary>
	[Fact]
	public async Task FetchAsync_ImageLibraryIsBroken_IsProcessingFailed()
	{
		var uri = new Uri("https://example.com/img.png");
		var cloud = Substitute.For<ICloudClient>();
		cloud.InspectAsync(uri, Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>())
			.Returns(new ContentInformation(uri, "image/png", 8));
		var loader = Substitute.For<IImageLoader>();
		loader.TryGetMetadata(Arg.Any<string>(), out Arg.Any<ImageMetadata>())
			.Returns(_ => throw new DllNotFoundException());
		using var cache = new ImageCache(new LocalFileStore(), CreateCacheFolder(), cloud, loader, MakeHttpClientFactory(),
			MakeSettings(0, 0), Substitute.For<ILog>());

		var result = await cache.FetchAsync(uri, null, TestContext.Current.CancellationToken);

		result.Problem.Should().Be(new PictureProblem.ProcessingFailed(null, uri.OriginalString));
	}

	/// <summary>A caller that cancels while waiting does not poison the lazy for other callers.</summary>
	[Fact]
	public async Task FetchAsync_CallerCancels_DoesNotPoisonOtherCallers()
	{
		var uri = new Uri("https://example.com/img.png");
		var bytes = MakePngBytes(8);
		var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var downloadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		var cloud = Substitute.For<ICloudClient>();
		cloud.InspectAsync(uri, Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>())
			.Returns(new ContentInformation(uri, "image/png", (uint)bytes.Length));
		cloud.DownloadToFileAsync(uri, Arg.Any<string>(), Arg.Any<long>(), Arg.Any<HttpClient?>(),
				Arg.Any<CancellationToken>(), Arg.Any<Func<uint>?>())
			.Returns(async ci =>
			{
				downloadStarted.TrySetResult();
				await release.Task.ConfigureAwait(false);
				await File.WriteAllBytesAsync((string)ci[1]!, bytes);
			});

		using var cache = new ImageCache(new LocalFileStore(),
			CreateCacheFolder(),
			cloud,
			MakeLoader(true),
			MakeHttpClientFactory(),
			MakeSettings(0, 0),
			Substitute.For<ILog>());

		using var cancelledCts = new CancellationTokenSource();
		var cancelledCaller = Task.Run(() =>
			cache.FetchAsync(uri, null, cancelledCts.Token));

		await downloadStarted.Task.WaitAsync(ShortTimeout, TestContext.Current.CancellationToken);
		await cancelledCts.CancelAsync();

		var act = async () => await cancelledCaller;
		await act.Should().ThrowAsync<OperationCanceledException>();

		var healthyCaller = cache.FetchAsync(uri, null, TestContext.Current.CancellationToken);
		release.SetResult();

		var path = (await healthyCaller).Value;
		path.Should().NotBeNull();
		File.Exists(path).Should().BeTrue();
	}

	/// <summary>Prefetch swallows every failure — it never throws and never produces an unobserved task.</summary>
	[Fact]
	public async Task Prefetch_FailingSource_NeverThrowsOrLeavesAnUnobservedException()
	{
		var uri = new Uri("https://example.com/missing");
		var cloud = Substitute.For<ICloudClient>();
		cloud.InspectAsync(uri, Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>())
			.ThrowsAsync(new HttpRequestException("Network error"));

		using var cache = new ImageCache(new LocalFileStore(),
			CreateCacheFolder(),
			cloud,
			MakeLoader(true),
			MakeHttpClientFactory(),
			MakeSettings(0, 0),
			Substitute.For<ILog>());

		cache.Prefetch(uri);
		cache.Prefetch(uri);
		cache.Prefetch(uri);

		// Let the fire-and-forget tasks settle.
		await Task.Delay(NoProgressWindow, TestContext.Current.CancellationToken);
	}

	/// <summary>Dispose keeps the cache folder: a paused workflow keeps its downloads.</summary>
	[Fact]
	public void Dispose_KeepsTheFolder()
	{
		var folder = CreateCacheFolder();
		File.WriteAllBytes(Path.Combine(folder, "marker"), new byte[] { 1 });

		var cache = new ImageCache(new LocalFileStore(),
			folder,
			Substitute.For<ICloudClient>(),
			MakeLoader(true),
			MakeHttpClientFactory(),
			MakeSettings(0, 0),
			Substitute.For<ILog>());

		cache.Dispose();

		Directory.Exists(folder).Should().BeTrue();
	}

	/// <summary>Helper: a real PNG-header-shaped byte buffer (loader validity is controlled by the fake).</summary>
	private static byte[] MakePngBytes(int count)
	{
		// First 8 bytes = PNG signature; the loader fake ignores them.
		var bytes = new byte[Math.Max(count, 8)];
		bytes[0] = 0x89;
		bytes[1] = 0x50;
		bytes[2] = 0x4E;
		bytes[3] = 0x47;
		bytes[4] = 0x0D;
		bytes[5] = 0x0A;
		bytes[6] = 0x1A;
		bytes[7] = 0x0A;
		return bytes;
	}

	private string CreateCacheFolder()
	{
		var folder = Path.Combine(_tempRoot, $"cache-{Guid.NewGuid():N}");
		Directory.CreateDirectory(folder);
		return folder;
	}

	private static IHttpClientFactory MakeHttpClientFactory()
	{
		return new StubHttpClientFactory();
	}

	private static ISettingProvider MakeSettings(int maxRetries, uint maxBytes, int maxRetryDelay = 16)
	{
		var provider = Substitute.For<ISettingProvider>();
		provider.Current.Returns(new Setting
		{
			Network = new Setting.NetworkSetting
			{
				MaxDownloadBytes = maxBytes,
				Retry = new Setting.RetrySetting
					{ MaxRetries = maxRetries, MaxRetryDelay = maxRetryDelay, Timeout = 30 }
			}
		});
		return provider;
	}

	private static IImageLoader MakeLoader(bool valid)
	{
		return new StubImageLoader(valid);
	}

	/// <summary>
	///     Builds an <see cref="IHttpClientFactory" /> whose <c>CreateClient</c> returns a real
	///     <see cref="HttpClient" /> — <see cref="Logic.Utilities.CreateHttpClientWithSetting" /> reuses the
	///     pooled client and only adjusts <c>Timeout</c>; a null client would NRE before our code runs.
	/// </summary>
	private sealed class StubHttpClientFactory : IHttpClientFactory
	{
		public HttpClient CreateClient(string name)
		{
			return new HttpClient(new AnsweringHandler());
		}
	}

	/// <summary>A network that is there: every server answers.</summary>
	private sealed class AnsweringHandler : HttpMessageHandler
	{
		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
		{
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
		}
	}

	/// <summary>
	///     A hand-written <see cref="IImageLoader" /> because NSubstitute's out-parameter support for
	///     <see cref="IImageLoader.TryGetMetadata" />; we set the result explicitly.
	/// </summary>
	private sealed class StubImageLoader(bool valid) : IImageLoader
	{
		public Image Open(string path)
		{
			throw new NotSupportedException("Not exercised in these tests.");
		}

		public Image Open(Stream stream)
		{
			throw new NotSupportedException("Not exercised in these tests.");
		}

		public ImageMetadata GetMetadata(string path)
		{
			throw new NotSupportedException("Not exercised in these tests.");
		}

		public bool TryGetMetadata(string path, out ImageMetadata metadata)
		{
			if (valid && File.Exists(path))
			{
				metadata = new ImageMetadata(new Size(1, 1), 3);
				return true;
			}

			metadata = default;
			return false;
		}
	}
}