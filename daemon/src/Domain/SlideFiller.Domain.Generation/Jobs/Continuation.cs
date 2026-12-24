/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Generation
 * File: Continuation.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Domain.Generation.Jobs;

/// <summary>What a worksheet does next, told from what is saved and what exists.</summary>
public abstract record Continuation
{
	/// <summary>Decides what a worksheet does next.</summary>
	/// <param name="saved">Slides the state says the working file holds.</param>
	/// <param name="records">Rows to make now.</param>
	/// <param name="slides">Slides in the working file, or <see langword="null" /> when there is none to read.</param>
	/// <param name="done">Whether the result this worksheet moved into place is there, and no move is left.</param>
	public static Continuation Of(int saved, int records, int? slides, bool done)
	{
		if (done && saved > 0 && saved >= records) return new Done();

		var kept = Math.Min(saved, slides ?? 0);
		if (kept == 0) return records == 0 ? new NothingToCreate() : new NewFile(saved > 0);

		var dropped = slides!.Value - kept;
		return kept >= records ? new Move(kept, dropped) : new GoOn(kept, dropped);
	}

	/// <summary>A new working file, from the first slide.</summary>
	/// <param name="StartedOver">Whether saved slides are lost.</param>
	public sealed record NewFile(bool StartedOver) : Continuation;

	/// <summary>The working file gets the slides it still lacks.</summary>
	/// <param name="Kept">Slides that stay.</param>
	/// <param name="Dropped">Slides past them that are made again.</param>
	public sealed record GoOn(int Kept, int Dropped) : Continuation;

	/// <summary>No slide is left to make: the working file goes into place.</summary>
	/// <param name="Kept">Slides that stay.</param>
	/// <param name="Dropped">Slides past them that go.</param>
	public sealed record Move(int Kept, int Dropped) : Continuation;

	/// <summary>The result is already in place.</summary>
	public sealed record Done : Continuation;

	/// <summary>There is no row and no saved slide, so no file is made.</summary>
	public sealed record NothingToCreate : Continuation;
}
