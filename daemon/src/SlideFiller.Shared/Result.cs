/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Shared
 * File: Result.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Diagnostics.CodeAnalysis;

namespace SlideFiller.Shared;

/// <summary>The value of an operation, or the problem that kept it from having one.</summary>
/// <typeparam name="T">The type of the value.</typeparam>
public readonly record struct Result<T> where T : class
{
	private Result(T? value, Problem? problem)
	{
		Value = value;
		Problem = problem;
	}

	/// <summary>The value, or <see langword="null" /> when there is a problem.</summary>
	public T? Value { get; }

	/// <summary>The problem, or <see langword="null" /> when there is a value.</summary>
	public Problem? Problem { get; }

	/// <summary>Tells the two cases apart.</summary>
	/// <param name="value">The value, when the operation succeeded.</param>
	/// <param name="problem">The problem, when it did not.</param>
	/// <returns>Whether there is a value.</returns>
	public bool TryGet([NotNullWhen(true)] out T? value, [NotNullWhen(false)] out Problem? problem)
	{
		value = Value;
		problem = value is null ? Problem ?? new UnexpectedProblem("The operation gave no result.") : null;
		return value is not null;
	}

	/// <summary>Gets the value.</summary>
	/// <exception cref="ProblemException">There is no value.</exception>
	public T Require()
	{
		return TryGet(out var value, out var problem) ? value : throw new ProblemException(problem);
	}

	/// <summary>Wraps a value.</summary>
	public static implicit operator Result<T>(T value)
	{
		return new Result<T>(value, null);
	}

	/// <summary>Wraps a problem.</summary>
	public static implicit operator Result<T>(Problem problem)
	{
		return new Result<T>(null, problem);
	}
}