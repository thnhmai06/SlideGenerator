/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: LogContents.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Application.Logging.Models;
using SlideFiller.Domain.Images.Cropping;
using SlideFiller.Shared;

namespace SlideFiller.Application.Generation.Models;

/// <summary>A workbook was read.</summary>
public sealed record WorkbookOpened : LogContent
{
	/// <inheritdoc />
	public override string Message => "Workbook opened.";
}

/// <summary>The rows of a worksheet were counted.</summary>
/// <param name="Rows">How many there are after the row filter.</param>
public sealed record WorksheetRead(int Rows) : LogContent
{
	/// <inheritdoc />
	public override string Message => $"Read {Rows} rows.";
}

/// <summary>The source has another number of rows than at the last attempt.</summary>
/// <param name="Before">The number of the last attempt.</param>
/// <param name="After">The number now.</param>
public sealed record WorksheetRowsChanged(int Before, int After) : LogContent
{
	/// <inheritdoc />
	public override string Message => $"The rows changed: {Before} rows before, {After} now.";
}

/// <summary>The saved slides are gone, so the worksheet begins at the first one.</summary>
public sealed record WorksheetStartedOver : LogContent
{
	/// <inheritdoc />
	public override string Message => "The saved slides are gone, so the worksheet starts over.";
}

/// <summary>The links to other slides are left out of the file.</summary>
public sealed record WorksheetSlideLinksRemoved : LogContent
{
	/// <inheritdoc />
	public override string Message => "The links to other slides are left out.";
}

/// <summary>The result is in place.</summary>
/// <param name="Path">The result.</param>
public sealed record WorksheetSaved(string Path) : LogContent
{
	/// <inheritdoc />
	public override string Message => $"Saved '{Path}'.";
}

/// <summary>There was no row, so no file is made.</summary>
public sealed record WorksheetNothingToCreate : LogContent
{
	/// <inheritdoc />
	public override string Message => "There is no row, so there is nothing to make.";
}

/// <summary>The texts of a slide were filled.</summary>
/// <param name="Count">How many placeholders were filled.</param>
public sealed record RowTextsFilled(int Count) : LogContent
{
	/// <inheritdoc />
	public override string Message => $"Filled {Count} placeholders.";
}

/// <summary>A picture of the source was put into a shape.</summary>
/// <param name="Shape">The name of the shape.</param>
/// <param name="Column">The column the picture came from.</param>
/// <param name="Crop">The crop that worked.</param>
/// <param name="Skipped">The crops before it that found nothing to go by, such as a face.</param>
public sealed record PicturePlaced(string Shape, string Column, RoiOption Crop, IReadOnlyList<RoiOption> Skipped)
	: LogContent
{
	/// <inheritdoc />
	public override string Message => $"Placed the picture of column '{Column}' into '{Shape}'.";
}

/// <summary>A picture was placed, but the app failed on the way to it.</summary>
/// <param name="Shape">The name of the shape.</param>
/// <param name="Causes">What was wrong with each source or crop that was tried.</param>
public sealed record PictureRecovered(string Shape, IReadOnlyList<Problem> Causes) : LogContent
{
	/// <inheritdoc />
	public override string Message =>
		$"The picture for '{Shape}' needed another way: {string.Join(" ", Causes.Select(cause => cause.Message.ReplaceLineEndings(" ")))}";
}

/// <summary>No column gave a picture for a shape.</summary>
/// <param name="Shape">The name of the shape.</param>
/// <param name="UsedFallback">Whether the fallback picture took its place; else the template's picture stays.</param>
/// <param name="Causes">What was wrong with each source that was tried; none when all columns are blank.</param>
public sealed record PictureMissing(string Shape, bool UsedFallback, IReadOnlyList<Problem> Causes) : LogContent
{
	/// <inheritdoc />
	public override string Message =>
		Causes.Count == 0
			? $"No picture for '{Shape}': the columns are blank."
			: $"No picture for '{Shape}': {string.Join(" ", Causes.Select(cause => cause.Message.ReplaceLineEndings(" ")))}";
}

/// <summary>A row has its slide.</summary>
/// <param name="Slide">The slide of the row, from 1.</param>
public sealed record RowDone(int Slide) : LogContent
{
	/// <inheritdoc />
	public override string Message => $"Row done on slide {Slide}.";
}
