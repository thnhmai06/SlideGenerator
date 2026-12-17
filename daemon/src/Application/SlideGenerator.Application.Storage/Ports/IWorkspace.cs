/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Storage
 * File: IWorkspace.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Application.Storage.Ports;

/// <summary>
///     Where the application keeps its working files; implemented by the host environment.
/// </summary>
public interface IWorkspace
{
	/// <summary>Gets the folder that holds one image-cache folder per workflow.</summary>
	string TempRoot { get; }

	/// <summary>Gets the folder that holds one <c>.log</c> file per workflow.</summary>
	string WorkflowLogFolder { get; }

	/// <summary>Gets the folder that receives the workbooks shipped in imported recipe packages.</summary>
	string ImportedWorkbooks { get; }

	/// <summary>Gets the folder that receives the presentations shipped in imported recipe packages.</summary>
	string ImportedPresentations { get; }

	/// <summary>Gets the folder that receives the fallback images shipped in imported recipe packages.</summary>
	string ImportedImages { get; }
}