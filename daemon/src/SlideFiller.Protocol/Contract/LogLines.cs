/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Protocol
 * File: LogLines.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Protocol.Contract;

#region Content

/// <summary>Content without data.</summary>
public sealed record PlainContent(string Type) : LogContent(Type);

/// <summary>A run started.</summary>
public sealed record WorksheetsContent(string Type, int Worksheets) : LogContent(Type);

/// <summary>A run is over.</summary>
public sealed record SummaryContent(string Type, int Worksheets, int Warnings, int Failed) : LogContent(Type);

/// <summary>The rows of a worksheet were read.</summary>
public sealed record RowsContent(string Type, int Rows) : LogContent(Type);

/// <summary>The number of rows differs from the last attempt.</summary>
public sealed record ChangeContent(string Type, int Before, int After) : LogContent(Type);

/// <summary>A result is in place.</summary>
public sealed record SavedContent(string Type, string Path) : LogContent(Type);

/// <summary>A column that gave no text for a row.</summary>
/// <param name="Error">The error of Excel in its cell, such as <c>#N/A</c>; <c>null</c> when it is blank.</param>
public sealed record SkippedColumn(string Column, string? Error);

/// <summary>Where the text of a placeholder came from.</summary>
/// <param name="Skipped">The columns before it that gave none.</param>
public sealed record FilledText(string Placeholder, string Column, IReadOnlyList<SkippedColumn> Skipped);

/// <summary>A placeholder that stays empty.</summary>
/// <param name="Skipped">Its columns, none of which gave a text.</param>
public sealed record MissingText(string Placeholder, IReadOnlyList<SkippedColumn> Skipped);

/// <summary>The texts of a row were filled.</summary>
public sealed record FilledContent(string Type, IReadOnlyList<FilledText> Texts) : LogContent(Type);

/// <summary>Some placeholders of a row stay empty.</summary>
public sealed record EmptyContent(string Type, IReadOnlyList<MissingText> Texts) : LogContent(Type);

/// <summary>The slide a row became.</summary>
public sealed record SlideContent(string Type, int Slide) : LogContent(Type);

/// <summary>A picture was put into its shape.</summary>
/// <param name="Skipped">The crops before it that found nothing to go by, such as a face.</param>
public sealed record PlacedContent(string Type, string Shape, string Column, Crop Crop, IReadOnlyList<Crop> Skipped)
	: LogContent(Type);

/// <summary>A picture was placed, but the app failed on the way to it.</summary>
/// <param name="Causes">What was wrong with each source or crop that was tried.</param>
public sealed record RecoveredContent(string Type, string Shape, IReadOnlyList<Problem> Causes) : LogContent(Type);

/// <summary>A shape did not get the picture of its cell.</summary>
/// <param name="Causes">Why each source that was tried did not do; none when all columns are blank.</param>
public sealed record MissingContent(string Type, string Shape, bool UsedFallback, IReadOnlyList<Problem> Causes)
	: LogContent(Type);

#endregion

#region Lines

/// <summary>How much a log line matters.</summary>
public enum LineLevel
{
	/// <summary>The finest detail.</summary>
	Trace,

	/// <summary>Technical detail.</summary>
	Debug,

	/// <summary>What a user reads.</summary>
	Information,

	/// <summary>Something to look at.</summary>
	Warning,

	/// <summary>Something failed.</summary>
	Error,

	/// <summary>Nothing can go on.</summary>
	Critical
}

/// <summary>A line of the log of a run.</summary>
/// <param name="Content">What the line says as data; <c>null</c> for a technical line.</param>
public sealed record LogLine(
	int Number,
	DateTimeOffset Timestamp,
	LineLevel Level,
	At At,
	int Attempt,
	LogContent? Content,
	string Message,
	string? Error);

/// <summary>A line of the log of the daemon.</summary>
public sealed record SystemLine(int Number, DateTimeOffset Timestamp, LineLevel Level, string Message, string? Error);

#endregion
