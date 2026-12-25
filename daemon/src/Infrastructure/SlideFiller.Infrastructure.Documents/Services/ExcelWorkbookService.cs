/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents
 * File: ExcelWorkbookService.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text;
using ExcelDataReader;
using ExcelDataReader.Exceptions;
using SlideFiller.Application.Documents.Ports;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Infrastructure.Documents.Adapters.Workbooks;
using SlideFiller.Shared;

namespace SlideFiller.Infrastructure.Documents.Services;

/// <summary>
///     ExcelDataReader implementation of <see cref="IWorkbookService" />. Reads the file whole into memory and
///     closes it, so a workbook holds no file handle and opens concurrently without shared state.
/// </summary>
internal sealed class ExcelWorkbookService : IWorkbookService
{
	// The library needs code page 1252 even for CSV; done here so a service built by hand works too.
	static ExcelWorkbookService()
	{
		Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
	}

	/// <inheritdoc />
	public Task<Result<Workbook>> OpenWorkbookAsync(WorkbookIdentifier identifier, CancellationToken ct = default)
	{
		ct.ThrowIfCancellationRequested();
		return Task.FromResult(Open(identifier, ct));
	}

	/// <inheritdoc />
	public async Task<Result<WorkbookSummary>> SummarizeWorkbookAsync(WorkbookIdentifier identifier,
		CancellationToken ct = default)
	{
		var opened = await OpenWorkbookAsync(identifier, ct).ConfigureAwait(false);
		if (!opened.TryGet(out var workbook, out var problem)) return problem;

		using (workbook)
		{
			return workbook.Summarize();
		}
	}

	/// <inheritdoc />
	public async Task<Result<RowPreview>> PreviewRowsAsync(WorkbookIdentifier identifier, string worksheet,
		RowFilter filter, CancellationToken ct = default)
	{
		var opened = await OpenWorkbookAsync(identifier, ct).ConfigureAwait(false);
		if (!opened.TryGet(out var workbook, out var problem)) return problem;

		using (workbook)
		{
			if (workbook.GetWorksheet(new WorksheetIdentifier(worksheet)) is not { } sheet)
				return new WorksheetProblem.NotFound(identifier.Path, worksheet);
			if (!filter.IsValid) return new WorksheetProblem.InvalidRowFilter(identifier.Path, worksheet);

			return sheet.Preview(filter);
		}
	}

	private static Result<Workbook> Open(WorkbookIdentifier identifier, CancellationToken ct)
	{
		var type = identifier.Type;
		var path = identifier.Path;
		var file = SourceFile.Read(path, () => new WorkbookProblem.NotFound(path),
			() => new WorkbookProblem.Locked(path));
		if (!file.TryGet(out var content, out var problem)) return problem;

		using (content)
		{
			try
			{
				return Read(content, type, identifier, ct);
			}
			catch (InvalidPasswordException)
			{
				return string.IsNullOrEmpty(identifier.Password)
					? new WorkbookProblem.PasswordRequired(path)
					: new WorkbookProblem.WrongPassword(path);
			}
			// Damaged content makes the reader throw nearly anything, from its own exceptions to an index out of range.
			catch (Exception ex) when (ex is not (OperationCanceledException or OutOfMemoryException))
			{
				return new WorkbookProblem.Corrupt(path);
			}
		}
	}

	private static ExcelWorkbook Read(Stream stream, WorkbookType type, WorkbookIdentifier identifier,
		CancellationToken ct)
	{
		var isText = type is WorkbookType.Csv or WorkbookType.Tsv;
		using var reader = isText
			? ExcelReaderFactory.CreateCsvReader(stream, CsvConfiguration(identifier))
			: ExcelReaderFactory.CreateReader(stream, new ExcelReaderConfiguration { Password = identifier.Password });

		var sheets = new List<ExcelWorksheet>();
		do
		{
			ct.ThrowIfCancellationRequested();
			// A text file has no sheets, so it is shown as one, named after the file.
			var name = isText ? Path.GetFileNameWithoutExtension(identifier.Path) : reader.Name;
			sheets.Add(ReadSheet(reader, name));
		} while (reader.NextResult());

		return new ExcelWorkbook(identifier, sheets);
	}

	private static ExcelReaderConfiguration CsvConfiguration(WorkbookIdentifier identifier)
	{
		var configuration = new ExcelReaderConfiguration();
		if (!string.IsNullOrEmpty(identifier.Separator))
			configuration.AutodetectSeparators = [identifier.Separator[0]];
		else if (identifier.Type == WorkbookType.Tsv)
			configuration.AutodetectSeparators = ['\t'];
		else
			// The library also tries '#', which a column of codes or hashtags holds far more often than it separates.
			configuration.AutodetectSeparators = [',', ';', '\t', '|'];
		return configuration;
	}

	/// <summary>
	///     Reads the current sheet and cuts it to the smallest rectangle that holds every non-empty cell, because the
	///     reader returns blank rows and columns around the data.
	/// </summary>
	private static ExcelWorksheet ReadSheet(IExcelDataReader reader, string name)
	{
		var cells = new List<string[]>();
		var failed = new List<(int Row, int Column)>();
		int minRow = int.MaxValue, maxRow = -1, minColumn = int.MaxValue, maxColumn = -1;
		for (var row = 0; reader.Read(); row++)
		{
			var values = new string[reader.FieldCount];
			for (var column = 0; column < values.Length; column++)
			{
				values[column] = CellText.Read(reader, column);
				if (values[column].Length == 0) continue;
				if (reader.GetCellError(column) is not null) failed.Add((row, column));
				minRow = Math.Min(minRow, row);
				maxRow = row;
				minColumn = Math.Min(minColumn, column);
				maxColumn = Math.Max(maxColumn, column);
			}

			cells.Add(values);
		}

		if (maxRow < 0) return new ExcelWorksheet(name, 1, 1, [], new Dictionary<int, IReadOnlySet<int>>());

		var rows = new List<IReadOnlyList<string>>();
		for (var row = minRow; row <= maxRow; row++)
		{
			var line = new string[maxColumn - minColumn + 1];
			for (var column = 0; column < line.Length; column++)
				line[column] = minColumn + column < cells[row].Length ? cells[row][minColumn + column] : string.Empty;
			rows.Add(line);
		}

		var errors = failed.GroupBy(cell => cell.Row - minRow).ToDictionary(group => group.Key,
			IReadOnlySet<int> (group) => group.Select(cell => cell.Column - minColumn).ToHashSet());
		return new ExcelWorksheet(name, minRow + 1, minColumn + 1, rows, errors);
	}
}