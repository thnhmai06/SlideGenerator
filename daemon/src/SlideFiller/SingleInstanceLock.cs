/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller
 * File: SingleInstanceLock.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller;

/// <summary>
///     Cross-platform single-instance guard. A file opened with <see cref="FileShare.None" /> is the lock: the
///     operating system releases it when the stream is disposed or the process dies, on whichever thread and
///     session that happens.
/// </summary>
/// <param name="lockPath">The lock file. It is never deleted, because deleting it races with a new owner on Unix.</param>
internal sealed class SingleInstanceLock(string lockPath) : IDisposable
{
	private readonly string _lockPath = Path.GetFullPath(lockPath);
	private FileStream? _lock;

	/// <inheritdoc />
	public void Dispose()
	{
		if (_lock is null) return;

		_lock.Dispose();
		_lock = null;
	}

	/// <summary>Tries to take the lock.</summary>
	/// <returns><see langword="true" /> if the lock was acquired; <see langword="false" /> if another instance holds it.</returns>
	public bool TryAcquire()
	{
		Directory.CreateDirectory(Path.GetDirectoryName(_lockPath)!);
		try
		{
			// .NET on Unix turns only FileShare.None into an exclusive flock.
			_lock = new FileStream(_lockPath, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
		}
		catch (IOException)
		{
			return false;
		}

		return true;
	}
}
