/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Host.Desktop
 * File: ISummaryCache.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Collections.Concurrent;
using SlideGenerator.Application.Documents.Presentations;
using SlideGenerator.Application.Documents.Workbooks;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Domain.Documents.Workbooks;

namespace SlideGenerator.Host.Desktop.Features.RecipeEditor.Services;

/// <summary>
///     Caches workbook and presentation summaries in memory, keyed by (path, last-write-time, and for a
///     workbook the preview flag) — the Recipe editor re-summarizes the same file on almost every render
///     (canvas redraw, source list refresh, …), and each call opens the file via Syncfusion. A stale entry is
///     evicted automatically the moment the file's last-write-time changes, so this never serves outdated data.
/// </summary>
public interface ISummaryCache
{
	/// <inheritdoc cref="IWorkbookService.SummarizeWorkbookAsync" />
	Task<WorkbookSummary> GetWorkbookAsync(WorkbookIdentifier identifier, bool getPreview = true,
		CancellationToken ct = default);

	/// <inheritdoc cref="IPresentationService.SummarizePresentationAsync" />
	Task<PresentationSummary> GetPresentationAsync(PresentationIdentifier identifier,
		CancellationToken ct = default);
}

/// <inheritdoc cref="ISummaryCache" />
public sealed class SummaryCache(IWorkbookService workbooks, IPresentationService presentations) : ISummaryCache
{
	private readonly
		ConcurrentDictionary<(string Path, DateTime LastWriteUtc), Task<PresentationSummary>>
		_presentations = new();

	private readonly ConcurrentDictionary<(string Path, DateTime LastWriteUtc, bool GetPreview), Task<WorkbookSummary>>
		_workbooks = new();

	/// <inheritdoc />
	public Task<WorkbookSummary> GetWorkbookAsync(WorkbookIdentifier identifier, bool getPreview = true,
		CancellationToken ct = default)
	{
		ct.ThrowIfCancellationRequested();
		var key = (BookPath: identifier.Path, File.GetLastWriteTimeUtc(identifier.Path), getPreview);
		return GetOrAddAsync(_workbooks, key,
			() => workbooks.SummarizeWorkbookAsync(identifier, getPreview, CancellationToken.None));
	}

	/// <inheritdoc />
	public Task<PresentationSummary> GetPresentationAsync(PresentationIdentifier identifier,
		CancellationToken ct = default)
	{
		ct.ThrowIfCancellationRequested();
		var key = (identifier.Path, File.GetLastWriteTimeUtc(identifier.Path));
		return GetOrAddAsync(_presentations, key,
			() => presentations.SummarizePresentationAsync(identifier, CancellationToken.None));
	}

	// The cached Task is shared across every caller for the same key, so it must not carry any one caller's
	// CancellationToken (cancelling caller A's request would fault the result caller B is awaiting) — the
	// factory above always passes CancellationToken.None to the inner service. A faulted result (e.g. the
	// workbook was open in Excel and locked) must not poison the key forever, since the file's last-write-time
	// won't change just because the lock clears — evict on failure so the next call retries.
	private static async Task<T> GetOrAddAsync<TKey, T>(ConcurrentDictionary<TKey, Task<T>> cache, TKey key,
		Func<Task<T>> factory)
		where TKey : notnull
	{
		var task = cache.GetOrAdd(key, _ => factory());
		try
		{
			return await task.ConfigureAwait(false);
		}
		catch
		{
			cache.TryRemove(new KeyValuePair<TKey, Task<T>>(key, task));
			throw;
		}
	}
}