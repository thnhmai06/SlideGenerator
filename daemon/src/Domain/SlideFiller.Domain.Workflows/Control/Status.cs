/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Workflows
 * File: Status.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Domain.Workflows.Control;

/// <summary>Where a job or a run stands.</summary>
public enum Status : byte
{
	/// <summary>Waits for a place and goes on by itself.</summary>
	Pending,

	/// <summary>Is being worked on.</summary>
	Running,

	/// <summary>Waits for the user to resume it.</summary>
	Paused,

	/// <summary>Is done.</summary>
	Complete,

	/// <summary>Cannot go on until its cause is repaired and it is resumed.</summary>
	Failed,

	/// <summary>Was stopped; its unfinished work is gone.</summary>
	Cancelled
}

/// <summary>What follows from a <see cref="Status" />.</summary>
public static class Statuses
{
	extension(Status status)
	{
		/// <summary>Whether it stands in the queue.</summary>
		public bool IsQueued => status is Status.Pending or Status.Running or Status.Paused;

		/// <summary>Whether it has ended.</summary>
		public bool IsOver => status is Status.Complete or Status.Failed or Status.Cancelled;

		/// <summary>Whether a job in this status accepts a pause.</summary>
		public bool CanPause => status is Status.Pending or Status.Running;

		/// <summary>Whether a job in this status accepts a resume.</summary>
		public bool CanResume => status is Status.Paused or Status.Failed;

		/// <summary>Whether a job in this status accepts a stop.</summary>
		public bool CanStop => status.IsQueued || status is Status.Failed;

		/// <summary>Whether a job in this status accepts being deleted.</summary>
		public bool CanDelete => status.IsOver;
	}

	/// <summary>Gets the status of a whole that is made of these parts.</summary>
	public static Status Combine(this IEnumerable<Status> statuses)
	{
		var seen = 0;
		foreach (var status in statuses) seen |= 1 << (int)status;
		bool Has(Status status) => (seen & (1 << (int)status)) != 0;

		if (Has(Status.Running)) return Status.Running;
		if (Has(Status.Pending)) return Status.Pending;
		if (Has(Status.Paused)) return Status.Paused;
		if (Has(Status.Failed)) return Status.Failed;
		return Has(Status.Cancelled) && !Has(Status.Complete) ? Status.Cancelled : Status.Complete;
	}
}
