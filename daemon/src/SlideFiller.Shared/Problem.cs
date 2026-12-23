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