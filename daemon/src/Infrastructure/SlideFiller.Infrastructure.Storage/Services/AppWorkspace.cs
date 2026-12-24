/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Storage
 * File: AppWorkspace.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Application.Storage.Ports;

namespace SlideFiller.Infrastructure.Storage.Services;

/// <summary>The per-user folders of the application as <see cref="IWorkspace" />.</summary>
internal sealed class AppWorkspace : IWorkspace
{
	/// <inheritdoc />
	public string CacheRoot => NameAndPaths.RunsFolder.CachePath;

	/// <inheritdoc />
	public string WorkingRoot => NameAndPaths.RunsFolder.WorkingPath;

	/// <inheritdoc />
	public string RunLogFolder => NameAndPaths.LogsFolder.RunsPath;
}
