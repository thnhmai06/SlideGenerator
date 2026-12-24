/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Workflows
 * File: LogContents.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Application.Logging.Models;

namespace SlideFiller.Application.Workflows.Models;

/// <summary>A run was started.</summary>
public sealed record WorkflowStarted(int Jobs) : LogContent
{
	/// <inheritdoc />
	public override string Message => $"Started with {Jobs} jobs.";
}

/// <summary>The user paused the run.</summary>
public sealed record WorkflowPaused : LogContent
{
	/// <inheritdoc />
	public override string Message => "Paused.";
}

/// <summary>The user resumed the run.</summary>
public sealed record WorkflowResumed : LogContent
{
	/// <inheritdoc />
	public override string Message => "Resumed.";
}

/// <summary>The user stopped the run.</summary>
public sealed record WorkflowStopped : LogContent
{
	/// <inheritdoc />
	public override string Message => "Stopped.";
}

/// <summary>The run ended.</summary>
public sealed record WorkflowFinished(int Jobs, int Warnings, int Failed) : LogContent
{
	/// <inheritdoc />
	public override string Message => $"Finished: {Jobs} jobs, {Failed} failed, {Warnings} warnings.";
}

/// <summary>A job waits for a place.</summary>
public sealed record JobWaiting : LogContent
{
	/// <inheritdoc />
	public override string Message => "Waiting for a place.";
}

/// <summary>A job runs for the first time.</summary>
public sealed record JobStarted : LogContent
{
	/// <inheritdoc />
	public override string Message => "Started.";
}

/// <summary>A job runs again.</summary>
public sealed record JobResumed : LogContent
{
	/// <inheritdoc />
	public override string Message => "Resumed.";
}

/// <summary>The user paused this job alone.</summary>
public sealed record JobPaused : LogContent
{
	/// <inheritdoc />
	public override string Message => "Paused.";
}

/// <summary>The user stopped this job alone.</summary>
public sealed record JobStopped : LogContent
{
	/// <inheritdoc />
	public override string Message => "Stopped.";
}
