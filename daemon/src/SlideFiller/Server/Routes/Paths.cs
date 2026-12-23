/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller
 * File: Paths.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Protocol.Contract;
using WorkbookIdentifier = SlideFiller.Domain.Documents.Workbooks.WorkbookIdentifier;

namespace SlideFiller.Server.Routes;

/// <summary>The paths a client may send.</summary>
internal static class Paths
{
	/// <exception cref="ArgumentException">The path is not absolute.</exception>
	public static string Full(string path)
	{
		return !path.Contains('\0') && Path.IsPathFullyQualified(path)
			? path
			: throw new ArgumentException($"The path '{path}' is not absolute.");
	}

	/// <exception cref="ArgumentException">The path is not absolute or not a workbook.</exception>
	public static WorkbookIdentifier Workbook(WorkbookFile file)
	{
		var workbook = new WorkbookIdentifier(Full(file.Path), file.Password, file.Separator);
		_ = workbook.Type;
		return workbook;
	}

	/// <exception cref="ArgumentException">The path is not absolute or not a template.</exception>
	public static PresentationIdentifier Template(string path)
	{
		var template = new PresentationIdentifier(Full(path));
		return template.Type == PresentationType.Ppsx
			? throw new ArgumentException($"A slide show cannot be a template: '{path}'.")
			: template;
	}
}
