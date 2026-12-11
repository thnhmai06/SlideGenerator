/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Documents
 * File: Workbook.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Domain.Documents.Workbooks;

/// <summary>A workbook, as a reader sees it. Disposing releases the underlying document.</summary>
public abstract class ReadOnlyWorkbook : IDisposable
{
	/// <summary>Gets the identifier the workbook was opened with.</summary>
	public abstract WorkbookIdentifier Identifier { get; }

	/// <summary>Gets the worksheets in order.</summary>
	public IEnumerable<ReadOnlyWorksheet> Worksheets => ReadOnlyWorksheets;

	/// <summary>Gets the worksheets to expose through <see cref="Worksheets" />.</summary>
	protected abstract IEnumerable<ReadOnlyWorksheet> ReadOnlyWorksheets { get; }

	/// <inheritdoc />
	public abstract void Dispose();

	/// <summary>Describes the workbook and its worksheets.</summary>
	/// <param name="getPreview">Whether to read the preview rows of each worksheet.</param>
	public WorkbookSummary Summarize(bool getPreview)
	{
		return new WorkbookSummary(Identifier, Worksheets.Select(sheet => sheet.Summarize(getPreview)).ToList());
	}

	/// <summary>Returns the worksheet <paramref name="worksheet" />, or <see langword="null" /> when there is none.</summary>
	public ReadOnlyWorksheet? GetWorksheet(WorksheetIdentifier worksheet)
	{
		return GetReadOnlyWorksheet(worksheet);
	}

	/// <summary>Finds the worksheet to expose through <see cref="GetWorksheet" />.</summary>
	protected abstract ReadOnlyWorksheet? GetReadOnlyWorksheet(WorksheetIdentifier worksheet);
}

/// <summary>A workbook whose worksheets can be changed.</summary>
public abstract class Workbook : ReadOnlyWorkbook
{
	/// <summary>Gets the worksheets in order.</summary>
	public new abstract IEnumerable<Worksheet> Worksheets { get; }

	/// <inheritdoc />
	protected sealed override IEnumerable<ReadOnlyWorksheet> ReadOnlyWorksheets => Worksheets;

	/// <summary>Returns the worksheet <paramref name="worksheet" />, or <see langword="null" /> when there is none.</summary>
	public new abstract Worksheet? GetWorksheet(WorksheetIdentifier worksheet);

	/// <summary>Saves the workbook back to the file it was opened from.</summary>
	public abstract void Save();

	/// <inheritdoc />
	protected sealed override ReadOnlyWorksheet? GetReadOnlyWorksheet(WorksheetIdentifier worksheet)
	{
		return GetWorksheet(worksheet);
	}
}

/// <summary>
///     Uniquely identifies an Excel workbook file.
/// </summary>
/// <param name="Path">The absolute or relative path to the workbook.</param>
/// <param name="Password">Optional password if the workbook is encrypted.</param>
/// <param name="Separator">Optional separator for text-based formats like CSV or TSV.</param>
public readonly record struct WorkbookIdentifier(string Path, string? Password = null, string? Separator = null)
{
	/// <summary>
	///     Gets the normalized absolute path to the workbook.
	/// </summary>
	public string Path
	{
		get;
		init => field = System.IO.Path.IsPathRooted(value) ? System.IO.Path.GetFullPath(value) : value;
	} = Path;

	/// <summary>
	///     Get the type of the workbook based on its file extension.
	/// </summary>
	public WorkbookType Type => BookTypeExtensions.FromExtension(System.IO.Path.GetExtension(Path));
}

/// <summary>
///     Specifies the supported file types for Excel-like workbooks.
/// </summary>
public enum WorkbookType : byte
{
	/// <summary>Excel 97-2003 Workbook (.xls)</summary>
	Xls,

	/// <summary>Excel Workbook (.xlsx)</summary>
	Xlsx,

	/// <summary>Excel Template (.xltx)</summary>
	Xltx,

	/// <summary>OpenDocument Spreadsheet (.ods)</summary>
	Ods,

	/// <summary>Comma-Separated Values (.csv)</summary>
	Csv,

	/// <summary>Tab-Separated Values (.tsv)</summary>
	Tsv
}

/// <summary>
///     Provides extension methods and utilities for <see cref="WorkbookType" />.
/// </summary>
public static class BookTypeExtensions
{
	/// <summary>
	///     Gets the standard file extension associated with the specified workbook type.
	/// </summary>
	/// <param name="type">The workbook type.</param>
	/// <returns>The file extension (e.g., ".xlsx").</returns>
	/// <exception cref="ArgumentOutOfRangeException">Thrown if the type is not recognized.</exception>
	public static string ToExtension(this WorkbookType type)
	{
		return type switch
		{
			WorkbookType.Xls => ".xls",
			WorkbookType.Xlsx => ".xlsx",
			WorkbookType.Xltx => ".xltx",
			WorkbookType.Ods => ".ods",
			WorkbookType.Csv => ".csv",
			WorkbookType.Tsv => ".tsv",
			_ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
		};
	}

	/// <summary>
	///     Resolves the <see cref="WorkbookType" /> from a file extension.
	/// </summary>
	/// <param name="extension">The file extension (case-insensitive).</param>
	/// <returns>The corresponding <see cref="WorkbookType" />.</returns>
	/// <exception cref="ArgumentException">Thrown if the extension is not supported.</exception>
	public static WorkbookType FromExtension(string extension)
	{
		return extension.ToLowerInvariant() switch
		{
			".xls" => WorkbookType.Xls,
			".xlsx" => WorkbookType.Xlsx,
			".xltx" => WorkbookType.Xltx,
			".ods" => WorkbookType.Ods,
			".csv" => WorkbookType.Csv,
			".tsv" => WorkbookType.Tsv,
			_ => throw new ArgumentException($"Unsupported file extension: {extension}", nameof(extension))
		};
	}
}

/// <summary>Describes a workbook and its worksheets.</summary>
/// <param name="Workbook">Identifies the summarized workbook.</param>
/// <param name="Worksheets">The summaries of the worksheets.</param>
public record WorkbookSummary(WorkbookIdentifier Workbook, IReadOnlyList<WorksheetSummary> Worksheets)
{
	/// <summary>Gets the file name of the workbook without its extension.</summary>
	public string Name => Path.GetFileNameWithoutExtension(Workbook.Path);
}