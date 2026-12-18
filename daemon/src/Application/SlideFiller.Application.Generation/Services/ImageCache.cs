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
using Microsoft.Extensions.Logging;
using Polly;
using Polly.Retry;
using SlideFiller.Application.Cloud.Ports;
using SlideFiller.Application.Generation.Logic;
using SlideFiller.Application.Images.Ports;
using SlideFiller.Application.Settings.Ports;
using SlideFiller.Application.Storage.Ports;
using SlideFiller.Domain.Cloud;
using SlideFiller.Domain.Settings;
using SlideFiller.Domain.Workflows.Workflows;
using SlideFiller.Shared;

namespace SlideFiller.Application.Generation.Services;

/// <summary>
///     One cache per workflow: dedupes inspections and downloads by the final resolved URI, validates each
///     download before caching, never retries a known failure within the run, prefetches in the background,
///     and is the single owner of the workflow's download folder.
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
	ILogger logger) : IDisposable
{
	private const int MaxParallelDownloads = 4;
	private readonly CancellationTokenSource _cts = new();
	private readonly SemaphoreSlim _downloadSlots = new(MaxParallelDownloads);
	private readonly ConcurrentDictionary<string, Lazy<Task<ImageFetch>>> _downloads = new();

	private readonly ConcurrentDictionary<string, Lazy<Task<Inspection>>> _inspections = new();
	private bool _disposed;

	/// <summary>
	///     Cancels the cache's internal token. The folder stays on disk, so a paused workflow keeps its downloads;
	///     the workflow deletes it when it finishes (<see cref="ImageCacheFactory.DeleteFolder" />). Idempotent.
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
	///     Returns the local file holding the image behind <paramref name="source" />, or why there is none: the
	///     resource is not an image, is unreachable, exceeds the size cap, or is undecodable.
	/// </summary>
	/// <param name="source">The image source URI as it appears in the worksheet cell.</param>
	/// <param name="onDownloading">Optional callback invoked exactly once, right before each distinct download starts.</param>
	/// <param name="ct">Token to cancel THIS caller's wait — does not cancel the shared work.</param>
	/// <exception cref="OperationCanceledException">Propagated when <paramref name="ct" /> is cancelled.</exception>
	public async Task<ImageFetch> FetchAsync(Uri source, Action<Uri>? onDownloading, CancellationToken ct)
	{
		var key = Normalize(source);
		var inspection = _inspections.GetOrAdd(
			key,
			_ => new Lazy<Task<Inspection>>(() => Shared(() => InspectAsync(source))));

		var inspected = await inspection.Value.WaitAsync(ct).ConfigureAwait(false);
		if (inspected.Content is not { } info) return new ImageFetch(null, inspected.Failure);

		// Relaxed MIME filter: only reject known non-image types. Unknown / null / octet-stream still download —
		// validation after the download decides whether the bytes are usable.
		if (!IsAcceptableMime(info.MimeType))
			return new ImageFetch(null, $"the link leads to {info.MimeType}, not an image");

		var target = info.Uri.AbsoluteUri.HashText();
		var download = _downloads.GetOrAdd(
			target,
			_ => new Lazy<Task<ImageFetch>>(() => Shared(() => DownloadAsync(info, target, onDownloading))));

		return await download.Value.WaitAsync(ct).ConfigureAwait(false);
	}

	/// <summary>
	///     Starts a best-effort background fetch for <paramref name="source" />. Swallows every failure
	///     (including cancellation) and never produces an unobserved task exception. Safe to call repeatedly
	///     with the same source — the underlying cache is shared.
	/// </summary>
	public void Prefetch(Uri source)
	{
		_ = PrefetchAsync(source);
	}

	/// <summary>
	///     Deletes every immediate sub-directory of <paramref name="rootPath" /> (when it exists) whose name
	///     is not in <paramref name="activeWorkflowIds" /> (a folder name that is not a workflow id is orphaned). Each folder
	///     is removed
	///     best-effort — a failed folder is logged and the next one continues.
	/// </summary>
	public static void DeleteOrphans(IFileStore files, string rootPath, IReadOnlySet<WorkflowId> activeWorkflowIds)
	{
		if (!files.DirectoryExists(rootPath)) return;

		string[] entries;
		try
		{
			entries = files.GetDirectories(rootPath);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			// Cannot even list — leave the rest alone.
			return;
		}

		foreach (var entry in entries)
		{
			var name = Path.GetFileName(entry);
			if (Guid.TryParse(name, out var id) && activeWorkflowIds.Contains(new WorkflowId(id))) continue;

			try
			{
				files.DeleteDirectory(entry, true);
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
				// Best effort — log and continue with the next entry.
			}
		}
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
	///     Whether asking again cannot help: the server refuses the request, or the redirects never ended. A timeout
	///     (408) and a rate limit (429) may pass.
	/// </summary>
	private static bool IsPermanent(Exception exception)
	{
		return exception is HttpRequestException { StatusCode: { } status } &&
		       (int)status is >= 300 and < 500 and not (408 or 429);
	}

	/// <summary>Says why a link gave no image, for the person who reads the workflow log.</summary>
	private static string Describe(Exception exception)
	{
		return exception is HttpRequestException { StatusCode: { } status } && (int)status is >= 300 and < 400
			? $"the link keeps redirecting ({(int)status})"
			: exception.Message;
	}

	/// <summary>
	///     Inspects <paramref name="source" /> once and caches the result. Any non-cancellation failure is
	///     logged and recorded so callers do not retry.
	/// </summary>
	/// <summary>
	///     Starts work that every caller shares outside the async context of the first one, so what it logs carries
	///     no job or row scope: it belongs to the workflow.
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
		using var httpClient = httpClientFactory.CreateHttpClientWithSetting(settingProvider);
		var retry = settingProvider.Current.Network.Retry;
		try
		{
			var content = await RetryAsync(
					retry, () => cloudClient.InspectAsync(source, httpClient, _cts.Token), _cts.Token)
				.ConfigureAwait(false);
			return new Inspection(content, null);
		}
		catch (OperationCanceledException) when (_cts.IsCancellationRequested)
		{
			throw;
		}
		catch (Exception ex)
		{
			logger.LogWarning(ex, "Inspect failed for {Source}.", source);
			return new Inspection(null, Describe(ex));
		}
	}

	/// <summary>
	///     Downloads the resource once into a sibling <c>.tmp</c>, validates it via
	///     <see cref="IImageLoader.TryGetMetadata" />, then moves it onto the final path.
	///     A previously cached final file is returned as-is (resume path). A leftover <c>.tmp</c> is never
	///     treated as a hit — it is overwritten on the next attempt. Any failure cleans up the tmp and
	///     returns its reason so the shared Lazy records the failure for the rest of the run.
	/// </summary>
	private async Task<ImageFetch> DownloadAsync(
		ContentInformation information, string target, Action<Uri>? onDownloading)
	{
		var final = Path.Combine(folder, target);
		if (files.FileExists(final)) return new ImageFetch(final, null);

		await _downloadSlots.WaitAsync(_cts.Token).ConfigureAwait(false);
		try
		{
			// A previous caller may have completed while we waited.
			if (files.FileExists(final)) return new ImageFetch(final, null);

			files.CreateDirectory(folder);
			var tmp = final + ".tmp";
			onDownloading?.Invoke(information.Uri);

			var maxBytes = (long)settingProvider.Current.Network.MaxDownloadBytes;
			using var httpClient = httpClientFactory.CreateHttpClientWithSetting(settingProvider);
			var retry = settingProvider.Current.Network.Retry;

			var rejected = false;
			try
			{
				await RetryAsync(
					retry,
					async () =>
					{
						try
						{
							await cloudClient
								.DownloadToFileAsync(information.Uri, tmp, maxBytes, httpClient, _cts.Token,
									() => settingProvider.Current.Network.MaxBytesPerSecond)
								.ConfigureAwait(false);
							return tmp;
						}
						catch (InvalidDataException)
						{
							rejected = true;
							return tmp;
						}
					},
					_cts.Token).ConfigureAwait(false);
			}
			catch (OperationCanceledException) when (_cts.IsCancellationRequested)
			{
				TryDelete(tmp);
				throw;
			}
			catch (Exception ex)
			{
				logger.LogWarning(ex, "Download failed for {Uri}.", information.Uri);
				TryDelete(tmp);
				return new ImageFetch(null, Describe(ex));
			}

			if (rejected)
			{
				logger.LogWarning("Skipped download exceeding MaxDownloadBytes: {Uri}", information.Uri);
				TryDelete(tmp);
				return new ImageFetch(null, $"the file is larger than the {maxBytes} byte limit");
			}

			// Validate the bytes are a real image BEFORE promoting to the final path.
			if (!imageLoader.TryGetMetadata(tmp, out _))
			{
				logger.LogWarning("Downloaded file is not a valid image: {Uri}", information.Uri);
				TryDelete(tmp);
				return new ImageFetch(null, "the downloaded file is not a valid image");
			}

			files.MoveFile(tmp, final, true);
			return new ImageFetch(final, null);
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
			await FetchAsync(source, null, _cts.Token).ConfigureAwait(false);
		}
		catch (Exception ex)
		{
			logger.LogDebug(ex, "Prefetch failed for {Source}.", source);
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

	/// <summary>What is known about a link: its content, or why there is none.</summary>
	private readonly record struct Inspection(ContentInformation? Content, string? Failure);

	#endregion
}

/// <summary>The outcome of fetching an image.</summary>
/// <param name="Path">The local file, or <see langword="null" /> when the image could not be had.</param>
/// <param name="Failure">Why there is no file; <see langword="null" /> when there is one.</param>
internal readonly record struct ImageFetch(string? Path, string? Failure);

/// <summary>
///     Builds <see cref="ImageCache" /> instances scoped to a workflow's temp folder and exposes the
///     orphan-folder cleanup used at startup.
/// </summary>
internal sealed class ImageCacheFactory(
	IFileStore files,
	ICloudClient cloudClient,
	IImageLoader imageLoader,
	IHttpClientFactory httpClientFactory,
	ISettingProvider settingProvider,
	IWorkspace workspace)
{
	/// <summary>Creates a new cache rooted at <c>%TEMP%\SlideFiller\{workflowId}</c>.</summary>
	/// <param name="workflowId">The workflow the cache serves.</param>
	/// <param name="logger">The log of the workflow's run; the cache is shared by its jobs, so it writes at workflow level.</param>
	public ImageCache Create(WorkflowId workflowId, ILogger logger)
	{
		var folder = Path.Combine(workspace.TempRoot, workflowId.ToString());
		return new ImageCache(
			files,
			folder,
			cloudClient,
			imageLoader,
			httpClientFactory,
			settingProvider,
			logger);
	}

	/// <summary>Deletes the downloads of a workflow that has finished, best-effort.</summary>
	/// <param name="workflowId">The finished workflow.</param>
	/// <param name="logger">The log of the workflow, told when the folder cannot be removed.</param>
	public void DeleteFolder(WorkflowId workflowId, ILogger logger)
	{
		var folder = Path.Combine(workspace.TempRoot, workflowId.ToString());
		try
		{
			if (files.DirectoryExists(folder)) files.DeleteDirectory(folder, true);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			logger.LogWarning(ex, "Failed to remove image cache folder '{Folder}'.", folder);
		}
	}

	/// <summary>Removes every workflow folder under the temp root that does not belong to an active workflow.</summary>
	public void DeleteOrphans(IReadOnlySet<WorkflowId> activeWorkflowIds)
	{
		ImageCache.DeleteOrphans(files, workspace.TempRoot, activeWorkflowIds);
	}
}