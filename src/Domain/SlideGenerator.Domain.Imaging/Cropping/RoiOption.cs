/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Imaging
 * File: RoiOption.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Domain.Imaging.Cropping;

/// <summary>
///     Base type for ROI / crop options. Use <see cref="AnchorOption" /> for anchor-point-based
///     cropping or <see cref="InterestOption" /> for interest content-aware cropping.
/// </summary>
public abstract record RoiOption
{
	/// <summary>Gets the top-level ROI strategy discriminator.</summary>
	public abstract RoiMode Mode { get; }
}

/// <summary>
///     Discriminates between the two top-level ROI strategies.
/// </summary>
public enum RoiMode : byte
{
	/// <summary>Anchor-point-based crop using geometry and optional face detection.</summary>
	Anchor,

	/// <summary>Content-aware crop using a library-specific interest strategy.</summary>
	Interest
}
