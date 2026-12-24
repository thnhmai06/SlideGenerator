/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Settings
 * File: SettingProblem.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Shared;

namespace SlideFiller.Domain.Settings;

/// <summary>Why the settings cannot be changed.</summary>
public abstract record SettingProblem : Problem
{
	/// <summary>Some numbers are outside their range.</summary>
	/// <param name="Fields">Every such field, by its path, such as <c>Performance.MaxConcurrentWorksheets</c>.</param>
	public sealed record OutOfRange(IReadOnlyList<string> Fields) : SettingProblem
	{
		/// <inheritdoc />
		public override string Message => $"These settings are out of range: {string.Join(", ", Fields)}.";
	}
}
