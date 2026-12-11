/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Workflows
 * File: ControlOutcome.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Domain.Workflows.Control;

/// <summary>The outcome of asking a workflow to pause, resume or stop.</summary>
public enum ControlOutcome : byte
{
	/// <summary>The request was accepted and has taken effect.</summary>
	Done,

	/// <summary>The workflow's current status does not allow the request.</summary>
	NotAllowed,

	/// <summary>There is no workflow with the given id.</summary>
	NotFound
}
