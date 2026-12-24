/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: RebalanceHandler.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideFiller.Application.Settings.Messages;
using SlideFiller.Application.Workflows.Services;

namespace SlideFiller.Application.Generation.Handlers;

/// <summary>Applies a new number of places to the worksheets that are running.</summary>
public sealed class RebalanceHandler(Runtime runtime) : INotificationHandler<SettingsChanged>
{
	/// <inheritdoc />
	public ValueTask Handle(SettingsChanged notification, CancellationToken cancellationToken)
	{
		runtime.Rebalance();
		return ValueTask.CompletedTask;
	}
}
