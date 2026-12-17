/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Settings
 * File: Setting.PreviewSetting.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Domain.Settings;

public sealed partial record Setting
{
	/// <summary>
	///     Setting related to the slide previews. It never changes a presentation.
	/// </summary>
	public sealed record PreviewSetting
	{
		/// <summary>
		///     Gets the font that draws the text of a slide whose own font is missing on this machine. A blank name counts
		///     as "Arial".
		/// </summary>
		public string FallbackFont
		{
			get;
			init => field = string.IsNullOrWhiteSpace(value) ? "Arial" : value;
		} = "Arial";
	}
}
