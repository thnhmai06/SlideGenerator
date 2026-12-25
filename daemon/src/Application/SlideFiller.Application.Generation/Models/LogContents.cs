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

/// <summary>No server answers, so the run waits for the network.</summary>
public sealed record NetworkLost : LogContent
{
	/// <inheritdoc />
	public override string Message => "The network is gone. Waiting for it.";
}

/// <summary>The network is back, and the run goes on.</summary>
public sealed record NetworkBack : LogContent
{
	/// <inheritdoc />
	public override string Message => "The network is back.";
}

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

/// <summary>A column that gave no text for a row.</summary>
/// <param name="Column">The name of the column.</param>
/// <param name="Error">The error of the spreadsheet in its cell, such as <c>#N/A</c>, or <see langword="null" /> when it is blank.</param>
public sealed record SkippedColumn(string Column, string? Error);

/// <summary>Where the text of a placeholder came from.</summary>
/// <param name="Placeholder">The name of the placeholder.</param>
/// <param name="Column">The column that gave the text.</param>
/// <param name="Skipped">The columns before it that gave none.</param>
public sealed record FilledText(string Placeholder, string Column, IReadOnlyList<SkippedColumn> Skipped);

/// <summary>A placeholder that stays empty.</summary>
/// <param name="Placeholder">The name of the placeholder.</param>
/// <param name="Skipped">Its columns, none of which gave a text.</param>
public sealed record MissingText(string Placeholder, IReadOnlyList<SkippedColumn> Skipped);

/// <summary>The texts of a slide were filled.</summary>
/// <param name="Texts">Each placeholder that has a text now.</param>
public sealed record RowTextsFilled(IReadOnlyList<FilledText> Texts) : LogContent
{
	/// <inheritdoc />
	public override string Message => $"Filled {Texts.Count} placeholders.";
}

/// <summary>No column gave a text for some placeholders of a row, so they stay empty.</summary>
/// <param name="Texts">Each placeholder without a text.</param>
public sealed record RowTextsMissing(IReadOnlyList<MissingText> Texts) : LogContent
{
	/// <inheritdoc />
	public override string Message =>
		$"No text for {string.Join(", ", Texts.Select(text => $"'{text.Placeholder}'"))}.";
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
