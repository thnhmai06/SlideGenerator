/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Workflows
 * File: Execution.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Application.Workflows.Services;

// Why a job is asked to end; a later, stronger reason replaces a weaker one.
internal enum Interruption
{
	None,
	Yield,
	Pause,
	Stop,
	Delete
}

// One time a job is at work: running it, or only dropping its unfinished work, which takes no place.
internal sealed class Execution(bool holdsPlace, Interruption interruption = Interruption.None)
{
	private readonly CancellationTokenSource _cts = new();

	public bool HoldsPlace => holdsPlace;

	public CancellationToken Token => _cts.Token;

	public Interruption Interruption { get; private set; } = interruption;

	// Whether the user did this to the job alone.
	public bool Alone { get; set; }

	public bool Interrupt(Interruption reason)
	{
		if (reason < Interruption) return false;

		Interruption = reason;
		// The callbacks of the job must not run here, under the lock of the runtime.
		_ = _cts.CancelAsync();
		return true;
	}
}
