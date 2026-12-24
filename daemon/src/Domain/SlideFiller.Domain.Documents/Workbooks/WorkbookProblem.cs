/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Documents
 * File: WorkbookProblem.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Shared;

namespace SlideFiller.Domain.Documents.Workbooks;

/// <summary>Why a workbook cannot be used.</summary>
/// <param name="Path">The file it is about.</param>
public abstract record WorkbookProblem(string Path) : Problem
{
	/// <summary>The workbook does not exist or cannot be reached.</summary>
	/// <param name="Path">The file it is about.</param>
	public sealed record NotFound(string Path) : WorkbookProblem(Path)
	{
		/// <inheritdoc />
		public override string Message => $"The workbook '{Path}' does not exist or cannot be reached.";
	}

	/// <summary>Another program holds the workbook.</summary>
	/// <param name="Path">The file it is about.</param>
	public sealed record Locked(string Path) : WorkbookProblem(Path)
	{
		/// <inheritdoc />
		public override string Message => $"The workbook '{Path}' is open in another program.";
	}

	/// <summary>The file cannot be read as a workbook.</summary>
	/// <param name="Path">The file it is about.</param>
	public sealed record Corrupt(string Path) : WorkbookProblem(Path)
	{
		/// <inheritdoc />
		public override string Message => $"The file '{Path}' cannot be read as a workbook.";
	}

	/// <summary>The workbook needs a password and none was given.</summary>
	/// <param name="Path">The file it is about.</param>
	public sealed record PasswordRequired(string Path) : WorkbookProblem(Path)
	{
		/// <inheritdoc />
		public override string Message => $"The workbook '{Path}' needs a password.";
	}

	/// <summary>The given password does not open the workbook.</summary>
	/// <param name="Path">The file it is about.</param>
	public sealed record WrongPassword(string Path) : WorkbookProblem(Path)
	{
		/// <inheritdoc />
		public override string Message => $"The password given for the workbook '{Path}' is wrong.";
	}

	/// <summary>None of the chosen worksheets of the workbook has a record.</summary>
	/// <param name="Path">The file it is about.</param>
	public sealed record NoRecords(string Path) : WorkbookProblem(Path)
	{
		/// <inheritdoc />
		public override string Message => $"No chosen worksheet of '{Path}' has a record.";
	}
}