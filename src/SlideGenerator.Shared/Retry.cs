/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Shared
 * File: Retry.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Shared;

/// <summary>Retry policies for transient failures.</summary>
public static class Retry
{
	/// <summary>
	///     Runs <paramref name="action" />, retrying up to <paramref name="maxRetries" /> times on
	///     failure (an exception, or a null result), waiting between attempts via
	///     <see cref="Math.ComputeBackoffDelay" /> (or <paramref name="delay" />
	///     if supplied, for tests). A genuine cancellation via <paramref name="ct" /> is never retried —
	///     it propagates immediately, and an exception on the final attempt also propagates (never swallowed).
	/// </summary>
	public static async Task<T?> ExecuteWithBackoffAsync<T>(
		int maxRetries,
		TimeSpan maxRetryDelay,
		Func<Task<T>> action,
		CancellationToken ct,
		Func<int, CancellationToken, Task>? delay = null)
	{
		delay ??= (attempt, innerCt) =>
			Task.Delay(Math.ComputeBackoffDelay(attempt, maxRetryDelay), innerCt);

		for (var attempt = 0; attempt <= maxRetries; attempt++)
		{
			T? result;
			try
			{
				result = await action().ConfigureAwait(false);
			}
			catch (OperationCanceledException) when (ct.IsCancellationRequested)
			{
				throw; // real cancellation/shutdown — never retried
			}
			catch (Exception) when (attempt < maxRetries)
			{
				result = default; // treated as a failed attempt below
			}

			if (result is not null || attempt == maxRetries) return result;

			await delay(attempt, ct).ConfigureAwait(false);
		}

		return default;
	}
}
