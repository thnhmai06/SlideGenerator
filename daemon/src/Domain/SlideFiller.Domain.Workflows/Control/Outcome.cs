/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Workflows
 * File: Outcome.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Domain.Workflows.Control;

/// <summary>Answer to a command: whether it was taken, not whether the work already followed.</summary>
public enum Outcome : byte
{
	/// <summary>The command was taken.</summary>
	Accepted,

	/// <summary>The item does not accept the command in its current status.</summary>
	NotAllowed,

	/// <summary>No such item.</summary>
	NotFound
}
