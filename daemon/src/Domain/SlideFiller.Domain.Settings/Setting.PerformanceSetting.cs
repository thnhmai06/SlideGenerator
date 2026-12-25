/*
 * Copyright (C) 2027 Mai Thành (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Settings
 * File: Setting.PerformanceSetting.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideFiller.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Domain.Settings;

public sealed partial record Setting
{
	/// <summary>
	///     Setting related to the execution and orchestration of worksheets.
	/// </summary>
	public sealed record PerformanceSetting
	{
		/// <summary>
		///     Gets the maximum number of concurrently running worksheets across the app —
		///     caps RAM usage from Workbook/Presentation instances held in memory during generation.
		/// </summary>
		public uint MaxConcurrentWorksheets { get; init; } = 5;
	}
}