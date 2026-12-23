/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Settings
 * File: Setting.UpdateSetting.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Domain.Settings;

public sealed partial record Setting
{
	/// <summary>
	///     Setting related to the updates of the app.
	/// </summary>
	public sealed record UpdateSetting
	{
		/// <summary>Gets whether updates are fetched without asking.</summary>
		public bool AutoUpdate { get; init; } = true;
	}
}
