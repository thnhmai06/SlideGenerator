/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Generation
 * File: AppWorkspace.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Generation.Ports;
using SlideGenerator.Infrastructure.Shared.Services;

namespace SlideGenerator.Infrastructure.Generation.Services;

/// <summary>The per-user folders of the application as <see cref="IWorkspace" />.</summary>
internal sealed class AppWorkspace : IWorkspace
{
	/// <inheritdoc />
	public string TempRoot => NameAndPaths.TempFolder.WorkflowsPath;

	/// <inheritdoc />
	public string WorkflowLogFolder => NameAndPaths.LogsFolder.WorkflowPath;
}