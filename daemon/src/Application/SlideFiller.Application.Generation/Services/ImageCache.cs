/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: ImageCache.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Collections.Concurrent;
using System.Net;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.Retry;
using SlideFiller.Application.Cloud.Ports;
using SlideFiller.Application.Generation.Logic;
using SlideFiller.Application.Images.Ports;
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Application.Settings.Ports;
using SlideFiller.Application.Storage.Ports;
using SlideFiller.Domain.Cloud;
using SlideFiller.Domain.Generation.Pictures;
using SlideFiller.Domain.Settings;
using SlideFiller.Shared;

namespace SlideFiller.Application.Generation.Services;

/// <summary>
///     One cache per run: dedupes inspections and downloads by the final resolved URI, validates each
///     download before caching, prefetches in the background, and is the single owner of the run's download folder.
///     What a server answered, a refusal too, is not asked again within the run. A link that gave no answer is asked again
///     for the next row that needs it, and while the network is gone the work waits for it (<see cref="NetworkWatch" />).
/// </summary>
/// <remarks>
///     <para>
///         Inspections are deduplicated by <c>source.GetLeftPart(UriPartial.Query)</c>; downloads are
///         deduplicated by <c>info.Uri.AbsoluteUri.HashText()</c> — the FINAL resolved URI. Two different
///         source URIs whose inspections land on the same final URI share one download and one file.
///     </para>
///     <para>
///         All shared work uses the cache's own <see cref="CancellationToken" />; per-caller cancellation
///         only cancels that caller's <see cref="Task.WaitAsync(CancellationToken)" /> and never poisons
///         the shared <see cref="Lazy{T}" /> for other callers.
///     </para>
/// </remarks>
internal sealed class ImageCache(
	IFileStore files,
	string folder,
	ICloudClient cloudClient,
	IImageLoader imageLoader,
	IHttpClientFactory httpClientFactory,
	ISettingProvider settingProvider,
	ILog log) : IDisposable
{
	private const int MaxParallelDownloads = 4;
	private readonly CancellationTokenSource _cts = new();
	private readonly SemaphoreSlim _downloadSlots = new(MaxParallelDownloads);
	private readonly ConcurrentDictionary<string, Lazy<Task<Result<string>>>> _downloads = new();

	private readonly ConcurrentDictionary<string, Lazy<Task<Inspection>>> _inspections = new();
	private readonly NetworkWatch _network = new(cloudClient, httpClientFactory, settingProvider, log);
	private bool _disposed;

	/// <summary>
	///     Cancels the cache's internal token. The folder stays on disk, so a paused run keeps its downloads;
	///     the run deletes it when it finishes (<see cref="ImageCacheFactory.DeleteFolder" />). Idempotent.
	/// </summary>
	public void Dispose()
	{
		if (_disposed) return;
		_disposed = true;

		try
		{
			_cts.Cancel();
		}
		catch (ObjectDisposedException)
		{
			// Already disposed — nothing to do.
		}

		// _downloadSlots / _cts are deliberately not disposed: fire-and-forget prefetches may still be unwinding
		// and would throw ObjectDisposedException on Release()/Token. Neither holds an OS handle here.
	}

	/// <summary>
	///     Returns the local file holding the image behind <paramref name="source" />, or the
	///     <see cref="PictureProblem" /> that says why there is none.
	/// </summary>
	/// <param name="source">The image source URI as it appears in the worksheet cell.</param>
	/// <param name="onDownloading">Optional callback invoked exactly once, right before each distinct download starts.</param>
	/// <param name="ct">Token to cancel THIS caller's wait — does not cancel the shared work.</param>
	/// <param name="onWaiting">Optional callback told when a wait for the network starts and when it ends.</param>
	/// <exception cref="OperationCanceledException">Propagated when <paramref name="ct" /> is cancelled.</exception>
	public async Task<Result<string>> FetchAsync(Uri source, Action<Uri>? onDownloading, CancellationToken ct,
		Action<bool>? onWaiting = null)
	{
		var fetched = await FetchOnceAsync(source, onDownloading, onWaiting, ct).ConfigureAwait(false);
		// Without an answer there is nothing to remember: the next row that needs the link asks again.
		if (fetched.Result.Problem is PictureProblem.LinkUnreachable { Status: null }) fetched.Forget();
		return fetched.Result;
	}

	private async Task<(Result<string> Result, Action Forget)> FetchOnceAsync(Uri source, Action<Uri>? onDownloading,
		Action<bool>? onWaiting, CancellationToken ct)
	{
		var key = Normalize(source);
		var inspection = _inspections.GetOrAdd(
			key,
			_ => new Lazy<Task<Inspection>>(() => Shared(() => InspectAsync(source))));

		var inspected = await FollowAsync(inspection.Value, onWaiting, ct).ConfigureAwait(false);
		if (inspected.Content is not { } info)
			return (new PictureProblem.LinkUnreachable(null, source.OriginalString, inspected.Status),
				() => _inspections.TryRemove(KeyValuePair.Create(key, inspection)));

		// Relaxed MIME filter: only reject known non-image types. Unknown / null / octet-stream still download —
		// validation after the download decides whether the bytes are usable.
		if (!IsAcceptableMime(info.MimeType))
			return (new PictureProblem.NotAPicture(null, source.OriginalString), () => { });

		var target = info.Uri.AbsoluteUri.HashText();
		var download = _downloads.GetOrAdd(
			target,
			_ => new Lazy<Task<Result<string>>>(() => Shared(() => DownloadAsync(source, info, target, onDownloading))));

		var result = await FollowAsync(download.Value, onWaiting, ct).ConfigureAwait(false);
		// The download is shared: its problem takes the source this caller asked for.
		if (result.Problem is PictureProblem problem) result = problem with { Source = source.OriginalString };
		return (result, () => _downloads.TryRemove(KeyValuePair.Create(target, download)));
	}

	/// <summary>
	///     Starts a best-effort background fetch for <paramref name="source" />. Swallows every failure
	///     (including cancellation) and never produces an unobserved task exception. Safe to call repeatedly
	///     with the same source — the underlying cache is shared.
	/// </summary>
	public void Prefetch(Uri source)
	{
		_network.Expect(source);
		_ = PrefetchAsync(source);
	}

	#region Private helpers

	/// <summary>
	///     Strips the fragment and lowercases scheme/host so semantically equivalent URIs dedupe to the same
	///     inspection entry.
	/// </summary>
	private static string Normalize(Uri source)
	{
		return source.GetLeftPart(UriPartial.Query);
	}

	/// <summary>
	///     <see langword="true" /> when the MIME is unknown / null / octet-stream (download + validate), or
	///     already an <c>image/*</c>; <see langword="false" /> only when the MIME is known and clearly
	///     non-image (e.g. <c>text/html</c>).
	/// </summary>
	private static bool IsAcceptableMime(string? mime)
	{
		if (string.IsNullOrWhiteSpace(mime)) return true;
		if (mime.StartsWith("image/", StringComparison.OrdinalIgnoreCase)) return true;
		if (mime.Equals("application/octet-stream", StringComparison.OrdinalIgnoreCase)) return true;
		if (mime.Equals("binary/octet-stream", StringComparison.OrdinalIgnoreCase)) return true;
		return false;
	}

	/// <summary>
	///     Runs <paramref name="action" /> with the network retry setting: a failure that may pass is retried with
	///     exponential backoff and jitter. The last attempt's exception propagates.
	/// </summary>
	private static async Task<T> RetryAsync<T>(Setting.RetrySetting retry, Func<Task<T>> action,
		CancellationToken ct)
	{
		if (retry.MaxRetries < 1) return await action().ConfigureAwait(false); // Polly needs at least one retry.

		var pipeline = new ResiliencePipelineBuilder()
			.AddRetry(new RetryStrategyOptions
			{
				MaxRetryAttempts = retry.MaxRetries,
				Delay = TimeSpan.FromSeconds(1),
				BackoffType = DelayBackoffType.Exponential,
				UseJitter = true,
				MaxDelay = TimeSpan.FromSeconds(retry.MaxRetryDelay),
				ShouldHandle = new PredicateBuilder()
					.Handle<Exception>(e => !ct.IsCancellationRequested && !IsPermanent(e))
			})
			.Build();
		return await pipeline.ExecuteAsync(async _ => await action().ConfigureAwait(false), ct).ConfigureAwait(false);
	}

	/// <summary>
	///     Asks the network as often as the settings say. When nothing answers because the network is gone, it waits for
	///     it and starts to count again, so a picture is never given up for that.
	/// </summary>
	/// <param name="source">The link as written in its cell, which is asked while waiting.</param>
	/// <param name="action">The request, made with a client of its own for each round of tries.</param>
	private async Task<T> ReachAsync<T>(Uri source, Func<HttpClient, Task<T>> action)
	{
		while (true)
		{
			var outages = _network.Outages;
			using var httpClient = httpClientFactory.CreateHttpClientWithSetting(settingProvider);
			try
			{
				return await RetryAsync(settingProvider.Current.Network.Retry, () => action(httpClient), _cts.Token)
					.ConfigureAwait(false);
			}
			catch (Exception ex) when (!_cts.IsCancellationRequested && IsSilence(ex))
			{
				if (!await _network.WaitAsync(source, outages, _cts.Token).ConfigureAwait(false)) throw;
			}
		}
	}

	// No answer at all, as opposed to a refusal.
	private static bool IsSilence(Exception exception)
	{
		return exception is HttpRequestException { StatusCode: null } or TimeoutException or OperationCanceledException
			or IOException;
	}

	/// <summary>Waits for shared work, and tells when it stands still because the network is gone.</summary>
	private async Task<T> FollowAsync<T>(Task<T> work, Action<bool>? onWaiting, CancellationToken ct)
	{
		while (onWaiting is not null && !work.IsCompleted)
		{
			await Task.WhenAny(work, _network.Lost).WaitAsync(ct).ConfigureAwait(false);
			if (work.IsCompleted) break;

			onWaiting(true);
			await Task.WhenAny(work, _network.Back).WaitAsync(ct).ConfigureAwait(false);
			onWaiting(false);
		}

		return await work.WaitAsync(ct).ConfigureAwait(false);
	}

	/// <summary>
	///     Whether asking again cannot help: the server refuses the request, or the redirects never ended. A timeout
	///     (408) and a rate limit (429) may pass.
	/// </summary>
	private static bool IsPermanent(Exception exception)
	{
		return exception is ProblemException
			or HttpRequestException { StatusCode: >= (HttpStatusCode)300 and < (HttpStatusCode)500
				and not (HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests) };
	}

	/// <summary>
	///     Starts work that every caller shares outside the async context of the first one, so what it logs carries
	///     no worksheet or row scope: it belongs to the run.
	/// </summary>
	private static Task<T> Shared<T>(Func<Task<T>> work)
	{
		using (ExecutionContext.SuppressFlow())
		{
			return Task.Run(work);
		}
	}

	private async Task<Inspection> InspectAsync(Uri source)
	{
		try
		{
			var content = await ReachAsync(source, client => cloudClient.InspectAsync(source, client, _cts.Token))
				.ConfigureAwait(false);
			return new Inspection(content, null);
		}
		catch (OperationCanceledException) when (_cts.IsCancellationRequested)
		{
			throw;
		}
		catch (Exception ex)
		{
			log.Write(LogLevel.Debug, $"'{source}' could not be inspected: {ex.GetType().Name}.");
			return new Inspection(null, Status(ex));
		}
	}

	/// <summary>
	///     Downloads the resource once into a sibling <c>.tmp</c>, validates it via
	///     <see cref="IImageLoader.TryGetMetadata" />, then moves it onto the final path.
	///     A previously cached final file is returned as-is (resume path). A leftover <c>.tmp</c> is never
	///     treated as a hit — it is overwritten on the next attempt. Any failure cleans up the tmp and
	///     returns its problem so the shared Lazy records the failure for the rest of the run.
	/// </summary>
	private async Task<Result<string>> DownloadAsync(
		Uri source, ContentInformation information, string target, Action<Uri>? onDownloading)
	{
		var final = Path.Combine(folder, target);
		if (files.FileExists(final)) return final;

		await _downloadSlots.WaitAsync(_cts.Token).ConfigureAwait(false);
		try
		{
			// A previous caller may have completed while we waited.
			if (files.FileExists(final)) return final;

			files.CreateDirectory(folder);
			var tmp = final + ".tmp";
			onDownloading?.Invoke(information.Uri);

			var maxBytes = (long)settingProvider.Current.Network.MaxDownloadBytes;
			var rejected = false;
			try
			{
				await ReachAsync(
					source,
					async client =>
					{
						try
						{
							await cloudClient
								.DownloadToFileAsync(information.Uri, tmp, maxBytes, client, _cts.Token,
									() => settingProvider.Current.Network.MaxBytesPerSecond)
								.ConfigureAwait(false);
							return tmp;
						}
						catch (InvalidDataException)
						{
							rejected = true;
							return tmp;
						}
					}).ConfigureAwait(false);
			}
			catch (OperationCanceledException) when (_cts.IsCancellationRequested)
			{
				TryDelete(tmp);
				throw;
			}
			catch (ProblemException)
			{
				// Not kept, so that the next one asking tries again.
				TryDelete(tmp);
				_downloads.TryRemove(target, out _);
				throw;
			}
			catch (Exception ex)
			{
				TryDelete(tmp);
				// A resolved address can carry a temporary token, so only its server is told.
				var server = information.Uri.GetComponents(UriComponents.SchemeAndServer, UriFormat.UriEscaped);
				log.Write(LogLevel.Debug, $"Download failed from {server}: {ex.GetType().Name}.");
				return new PictureProblem.LinkUnreachable(null, information.Uri.OriginalString, Status(ex));
			}

			if (rejected)
			{
				TryDelete(tmp);
				return new PictureProblem.TooLarge(null, information.Uri.OriginalString);
			}

			// Validate the bytes are a real image BEFORE promoting to the final path.
			try
			{
				if (!imageLoader.TryGetMetadata(tmp, out _))
				{
					TryDelete(tmp);
					return new PictureProblem.NotAPicture(null, information.Uri.OriginalString);
				}
			}
			catch (Exception ex) when (IImageLoader.IsBroken(ex))
			{
				TryDelete(tmp);
				log.Write(LogLevel.Debug, $"The image library does not work: {ex.GetType().Name}.");
				return new PictureProblem.ProcessingFailed(null, information.Uri.OriginalString);
			}

			files.MoveFile(tmp, final, true);
			_network.Answered(information.Uri);
			return final;
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			// The folder of the cache, not the link. Not kept either: the next one asking tries again.
			_downloads.TryRemove(target, out _);
			log.Write(LogLevel.Debug, "The cache cannot be written.", ex);
			throw new ProblemException(DiskFullProblem.Caused(ex)
				? new DiskFullProblem(folder)
				: new NotWritableProblem(folder));
		}
		finally
		{
			_downloadSlots.Release();
		}
	}

	private async Task PrefetchAsync(Uri source)
	{
		try
		{
			// Its failure is kept for the row it was fetched for.
			await FetchOnceAsync(source, null, null, _cts.Token).ConfigureAwait(false);
		}
		catch (Exception ex)
		{
			log.Write(LogLevel.Debug, $"Prefetch of '{source}' failed: {ex.GetType().Name}.");
		}
	}

	private void TryDelete(string path)
	{
		try
		{
			if (files.FileExists(path)) files.DeleteFile(path);
		}
		catch (IOException)
		{
			// best-effort
		}
		catch (UnauthorizedAccessException)
		{
			// best-effort
		}
	}

	private static int? Status(Exception exception)
	{
		return (int?)(exception as HttpRequestException)?.StatusCode;
	}

	/// <summary>What is known about a link: its content, or the status it was refused with, if any.</summary>
	private readonly record struct Inspection(ContentInformation? Content, int? Status);

	#endregion
}

/// <summary>
///     Builds <see cref="ImageCache" /> instances scoped to a run's cache folder.
/// </summary>
internal sealed class ImageCacheFactory(
	IFileStore files,
	ICloudClient cloudClient,
	IImageLoader imageLoader,
	IHttpClientFactory httpClientFactory,
	ISettingProvider settingProvider,
	IWorkspace workspace)
{
	/// <summary>Creates a new cache in the folder of the run under <see cref="IWorkspace.CacheRoot" />.</summary>
	/// <param name="run">The run the cache serves.</param>
	/// <param name="log">The log of the run; the cache is shared by its worksheets, so it writes at run level.</param>
	public ImageCache Create(string run, ILog log)
	{
		var folder = Path.Combine(workspace.CacheRoot, Naming.FolderName(run));
		return new ImageCache(
			files,
			folder,
			cloudClient,
			imageLoader,
			httpClientFactory,
			settingProvider,
			log);
	}

	/// <summary>Deletes the downloads of a run that has finished, best-effort.</summary>
	/// <param name="run">The finished run.</param>
	/// <param name="log">The log of the run, told when the folder cannot be removed.</param>
	public void DeleteFolder(string run, ILog log)
	{
		var folder = Path.Combine(workspace.CacheRoot, Naming.FolderName(run));
		try
		{
			if (files.DirectoryExists(folder)) files.DeleteDirectory(folder, true);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			log.Write(LogLevel.Warning, $"Failed to remove image cache folder '{folder}'.", ex);
		}
	}
}