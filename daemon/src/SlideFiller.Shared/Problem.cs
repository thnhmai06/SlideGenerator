/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Shared
 * File: Problem.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Shared;

/// <summary>
///     Something that went wrong, as data: each kind is a type with its own fields, so a client can write the sentence
///     in its own language.
/// </summary>
public abstract record Problem
{
	/// <summary>One English sentence for whoever reads a log. Nothing depends on its wording.</summary>
	public abstract string Message { get; }
}

/// <summary>A failure nobody foresaw. A case that a user can cause and repair gets a type of its own.</summary>
/// <param name="Reason">What happened, usually the message of an exception.</param>
public sealed record UnexpectedProblem(string Reason) : Problem
{
	/// <inheritdoc />
	public override string Message => Reason;
}

/// <summary>The app cannot write where it keeps its own files, though there is room.</summary>
/// <param name="Path">The file or folder that could not be written.</param>
public sealed record NotWritableProblem(string Path) : Problem
{
	/// <inheritdoc />
	public override string Message => $"'{Path}' could not be written.";
}

/// <summary>A disk had no room for what was being written. What was saved before stays.</summary>
/// <param name="Path">The file or folder that could not be written.</param>
public sealed record DiskFullProblem(string Path) : Problem
{
	/// <inheritdoc />
	public override string Message => $"The disk is full: '{Path}' could not be written.";

	/// <summary>Whether writing failed because the disk, or the user's share of it, is full.</summary>
	/// <param name="error">What writing threw.</param>
	public static bool Caused(Exception error)
	{
		// Windows gives the code in the low word of an HRESULT; elsewhere the result is the errno itself.
		if (error is not IOException) return false;
		if (OperatingSystem.IsWindows()) return (error.HResult & 0xFFFF) is 39 or 112;
		return error.HResult == 28 || error.HResult == (OperatingSystem.IsLinux() ? 122 : 69);
	}
}