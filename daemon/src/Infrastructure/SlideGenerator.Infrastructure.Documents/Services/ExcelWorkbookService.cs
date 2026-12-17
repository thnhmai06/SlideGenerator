/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents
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
using SlideGenerator.Application.Documents.Ports;
using SlideGenerator.Domain.Documents.Workbooks;
using SlideGenerator.Infrastructure.Documents.Adapters.Workbooks;

namespace SlideGenerator.Infrastructure.Documents.Services;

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
	public Task<Workbook> OpenWorkbookAsync(WorkbookIdentifier identifier, CancellationToken ct = default)
	{
		ct.ThrowIfCancellationRequested();
		return Task.FromResult<Workbook>(Read(identifier, ct));
	}

	/// <inheritdoc />
	public async Task<WorkbookSummary> SummarizeWorkbookAsync(WorkbookIdentifier identifier, bool getPreview = true,
		CancellationToken ct = default)
	{
		if (!File.Exists(identifier.Path))
			throw new FileNotFoundException("Workbook not found.", identifier.Path);

		using var workbook = await OpenWorkbookAsync(identifier, ct).ConfigureAwait(false);
		return workbook.Summarize(getPreview);
	}

	private static ExcelWorkbook Read(WorkbookIdentifier identifier, CancellationToken ct)
	{
		using var stream = new FileStream(identifier.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
		using var reader = identifier.Type is WorkbookType.Csv or WorkbookType.Tsv
			? ExcelReaderFactory.CreateCsvReader(stream, CsvConfiguration(identifier))
			: ExcelReaderFactory.CreateReader(stream, new ExcelReaderConfiguration { Password = identifier.Password });

		var sheets = new List<ExcelWorksheet>();
		do
		{
			ct.ThrowIfCancellationRequested();
			var name = identifier.Type is WorkbookType.Csv or WorkbookType.Tsv
				? Path.GetFileNameWithoutExtension(identifier.Path)
				: reader.Name;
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
		return configuration;
	}

	/// <summary>
	///     Reads the current sheet and cuts it to the smallest rectangle that holds every non-empty cell, because the
	///     reader returns blank rows and columns around the data.
	/// </summary>
	private static ExcelWorksheet ReadSheet(IExcelDataReader reader, string name)
	{
		var cells = new List<string[]>();
		int minRow = int.MaxValue, maxRow = -1, minColumn = int.MaxValue, maxColumn = -1;
		for (var row = 0; reader.Read(); row++)
		{
			var values = new string[reader.FieldCount];
			for (var column = 0; column < values.Length; column++)
			{
				values[column] = CellText.Read(reader, column);
				if (values[column].Length == 0) continue;
				minRow = Math.Min(minRow, row);
				maxRow = row;
				minColumn = Math.Min(minColumn, column);
				maxColumn = Math.Max(maxColumn, column);
			}

			cells.Add(values);
		}

		if (maxRow < 0) return new ExcelWorksheet(name, 1, 1, []);

		var rows = new List<IReadOnlyList<string>>();
		for (var row = minRow; row <= maxRow; row++)
		{
			var line = new string[maxColumn - minColumn + 1];
			for (var column = 0; column < line.Length; column++)
				line[column] = minColumn + column < cells[row].Length ? cells[row][minColumn + column] : string.Empty;
			rows.Add(line);
		}

		return new ExcelWorksheet(name, minRow + 1, minColumn + 1, rows);
	}
}
