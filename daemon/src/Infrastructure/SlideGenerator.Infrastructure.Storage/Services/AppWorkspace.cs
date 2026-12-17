/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Storage
 * File: AppWorkspace.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Storage.Ports;

namespace SlideGenerator.Infrastructure.Storage.Services;

/// <summary>The per-user folders of the application as <see cref="IWorkspace" />.</summary>
internal sealed class AppWorkspace : IWorkspace
{
	/// <inheritdoc />
	public string TempRoot => NameAndPaths.TempFolder.WorkflowsPath;

	/// <inheritdoc />
	public string WorkflowLogFolder => NameAndPaths.LogsFolder.WorkflowPath;

	/// <inheritdoc />
	public string ImportedWorkbooks => NameAndPaths.ImportedFolder.WorkbooksPath;

	/// <inheritdoc />
	public string ImportedPresentations => NameAndPaths.ImportedFolder.PresentationsPath;

	/// <inheritdoc />
	public string ImportedImages => NameAndPaths.ImportedFolder.ImagesPath;
}