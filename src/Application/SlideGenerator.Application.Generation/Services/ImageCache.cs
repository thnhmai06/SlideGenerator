/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Generation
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
using SlideGenerator.Application.Cloud.Ports;
using SlideGenerator.Application.Generation.Logic;
using SlideGenerator.Application.Images.Ports;
using SlideGenerator.Application.Settings.Ports;
using SlideGenerator.Application.Storage.Ports;
using SlideGenerator.Domain.Cloud;
using SlideGenerator.Domain.Settings;
using SlideGenerator.Domain.Workflows.Workflows;
using SlideGenerator.Shared;

namespace SlideGenerator.Application.Generation.Services;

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
	ILogger<ImageCache> logger) : IDisposable
{
	private const int MaxParallelDownloads = 4;
	private readonly CancellationTokenSource _cts = new();
	private readonly SemaphoreSlim _downloadSlots = new(MaxParallelDownloads);
	private readonly ConcurrentDictionary<string, Lazy<Task<string?>>> _downloads = new();

	private readonly ConcurrentDictionary<string, Lazy<Task<ContentInformation?>>> _inspections = new();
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
	///     Returns the local file holding the image behind <paramref name="source" />, or <see langword="null" />
	///     when the resource is not an image, is unreachable, exceeds the size cap, or is undecodable.
	/// </summary>
	/// <param name="source">The image source URI as it appears in the worksheet cell.</param>
	/// <param name="onDownloading">Optional callback invoked exactly once, right before each distinct download starts.</param>
	/// <param name="ct">Token to cancel THIS caller's wait — does not cancel the shared work.</param>
	/// <exception cref="OperationCanceledException">Propagated when <paramref name="ct" /> is cancelled.</exception>
	public async Task<string?> GetImagePathAsync(Uri source, Action<Uri>? onDownloading, CancellationToken ct)
	{
		var key = Normalize(source);
		var inspection = _inspections.GetOrAdd(
			key,
			_ => new Lazy<Task<ContentInformation?>>(() => InspectAsync(source)));

		ContentInformation? inspected;
		try
		{
			inspected = await inspection.Value.WaitAsync(ct).ConfigureAwait(false);
		}
		catch (OperationCanceledException) when (ct.IsCancellationRequested)
		{
			throw;
		}

		if (inspected is not { } info) return null;

		// Relaxed MIME filter: only reject known non-image types. Unknown / null / octet-stream still download —
		// validation after the download decides whether the bytes are usable.
		if (!IsAcceptableMime(info.MimeType)) return null;

		var target = info.Uri.AbsoluteUri.HashText();
		var download = _downloads.GetOrAdd(
			target,
			_ => new Lazy<Task<string?>>(() => DownloadAsync(info, target, onDownloading)));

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
	///     Runs <paramref name="action" /> with the network retry setting: an exception or a <see langword="null" />
	///     result is retried with exponential backoff and jitter; cancellation is never retried. The last
	///     attempt's exception propagates, its <see langword="null" /> result is returned.
	/// </summary>
	private static async Task<T?> RetryAsync<T>(Setting.RetrySetting retry, Func<Task<T?>> action,
		CancellationToken ct)
	{
		if (retry.MaxRetries < 1) return await action().ConfigureAwait(false); // Polly needs at least one retry.

		var pipeline = new ResiliencePipelineBuilder<T?>()
			.AddRetry(new RetryStrategyOptions<T?>
			{
				MaxRetryAttempts = retry.MaxRetries,
				Delay = TimeSpan.FromSeconds(1),
				BackoffType = DelayBackoffType.Exponential,
				UseJitter = true,
				MaxDelay = TimeSpan.FromSeconds(retry.MaxRetryDelay),
				ShouldHandle = new PredicateBuilder<T?>().Handle<Exception>(e => e is not OperationCanceledException)
					.HandleResult(result => result is null)
			})
			.Build();
		return await pipeline.ExecuteAsync(async _ => await action().ConfigureAwait(false), ct).ConfigureAwait(false);
	}

	/// <summary>
	///     Inspects <paramref name="source" /> once and caches the result. Any non-cancellation failure is
	///     logged and surfaced as <see langword="null" /> so callers do not retry.
	/// </summary>
	private async Task<ContentInformation?> InspectAsync(Uri source)
	{
		using var httpClient = httpClientFactory.CreateHttpClientWithSetting(settingProvider);
		var retry = settingProvider.Current.Network.Retry;
		try
		{
			return await RetryAsync(
					retry, () => cloudClient.InspectAsync(source, httpClient, _cts.Token), _cts.Token)
				.ConfigureAwait(false);
		}
		catch (OperationCanceledException) when (_cts.IsCancellationRequested)
		{
			throw;
		}
		catch (Exception ex)
		{
			logger.LogWarning(ex, "Inspect failed for {Source}.", source);
			return null;
		}
	}

	/// <summary>
	///     Downloads the resource once into a sibling <c>.tmp</c>, validates it via
	///     <see cref="IImageLoader.TryGetMetadata" />, then moves it onto the final path.
	///     A previously cached final file is returned as-is (resume path). A leftover <c>.tmp</c> is never
	///     treated as a hit — it is overwritten on the next attempt. Any failure cleans up the tmp and
	///     returns <see langword="null" /> so the shared Lazy records the failure for the rest of the run.
	/// </summary>
	private async Task<string?> DownloadAsync(ContentInformation information, string target, Action<Uri>? onDownloading)
	{
		var final = Path.Combine(folder, target);
		if (files.FileExists(final)) return final;

		await _downloadSlots.WaitAsync(_cts.Token).ConfigureAwait(false);
		try
		{
			if (files.FileExists(final)) return final; // a previous caller may have completed while we waited.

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
								.DownloadToFileAsync(information.Uri, tmp, maxBytes, httpClient, _cts.Token)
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
				return null;
			}

			if (rejected)
			{
				logger.LogWarning("Skipped download exceeding MaxDownloadBytes: {Uri}", information.Uri);
				TryDelete(tmp);
				return null;
			}

			// Validate the bytes are a real image BEFORE promoting to the final path.
			if (!imageLoader.TryGetMetadata(tmp, out _))
			{
				logger.LogWarning("Downloaded file is not a valid image: {Uri}", information.Uri);
				TryDelete(tmp);
				return null;
			}

			files.MoveFile(tmp, final, true);
			return final;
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
			await GetImagePathAsync(source, null, _cts.Token).ConfigureAwait(false);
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

	#endregion
}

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
	IWorkspace workspace,
	ILoggerFactory loggerFactory)
{
	/// <summary>Creates a new cache rooted at <c>%TEMP%\SlideGenerator\{workflowId}</c>.</summary>
	public ImageCache Create(WorkflowId workflowId)
	{
		var folder = Path.Combine(workspace.TempRoot, workflowId.ToString());
		return new ImageCache(
			files,
			folder,
			cloudClient,
			imageLoader,
			httpClientFactory,
			settingProvider,
			loggerFactory.CreateLogger<ImageCache>());
	}

	/// <summary>Deletes the downloads of a workflow that has finished, best-effort.</summary>
	/// <param name="workflowId">The finished workflow.</param>
	public void DeleteFolder(WorkflowId workflowId)
	{
		var folder = Path.Combine(workspace.TempRoot, workflowId.ToString());
		try
		{
			if (files.DirectoryExists(folder)) files.DeleteDirectory(folder, true);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			loggerFactory.CreateLogger<ImageCache>()
				.LogWarning(ex, "Failed to remove image cache folder '{Folder}'.", folder);
		}
	}

	/// <summary>Removes every workflow folder under the temp root that does not belong to an active workflow.</summary>
	public void DeleteOrphans(IReadOnlySet<WorkflowId> activeWorkflowIds)
	{
		ImageCache.DeleteOrphans(files, workspace.TempRoot, activeWorkflowIds);
	}
}