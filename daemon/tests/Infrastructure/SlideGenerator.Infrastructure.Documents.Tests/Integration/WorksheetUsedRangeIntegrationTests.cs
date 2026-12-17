/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents.Tests
 * File: WorksheetUsedRangeIntegrationTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideGenerator.Domain.Documents.Workbooks;
using SlideGenerator.Infrastructure.Documents.Services;
using Xunit;

namespace SlideGenerator.Infrastructure.Documents.Tests.Integration;

/// <summary>
///     Integration tests for <see cref="Worksheet.RowCount" />, <see cref="Worksheet.ColumnCount" />
///     and <see cref="Worksheet.GetRowValues" /> against real workbooks whose used range does not start at A1.
/// </summary>
[Trait("Category", "Integration")]
public sealed class WorksheetUsedRangeIntegrationTests : IDisposable
{
	private readonly string _folder =
		Path.Combine(Path.GetTempPath(), "SlideGenerator.Tests", Guid.NewGuid().ToString("N"));

	/// <inheritdoc />
	public void Dispose()
	{
		try
		{
			Directory.Delete(_folder, true);
		}
		catch (IOException)
		{
			// Temp files are best-effort cleanup; a stuck handle must not fail the test run.
		}
	}

	/// <summary>
	///     Verifies that a header at row 3 followed by two data rows counts as three used-range rows, and that
	///     row 1 is the header relative to the used range rather than absolute worksheet row 1.
	/// </summary>
	[Fact]
	public async Task RowCount_HeaderAtRow3WithTwoDataRows_CountsOnlyUsedRangeRows()
	{
		using var workbook = await CreateAndOpenAsync("header-at-a3.xlsx", new Dictionary<string, string>
		{
			["A3"] = "Name",
			["B3"] = "Value",
			["A4"] = "alpha",
			["B4"] = "1",
			["A5"] = "beta",
			["B5"] = "2",
		});
		var worksheet = workbook.Worksheets.Single();

		worksheet.RowCount.Should().Be(3);
		worksheet.GetRowValues(1).Should().Equal("Name", "Value");
		worksheet.GetRowValues(2).Should().Equal("alpha", "1");
		worksheet.GetRowValues(3).Should().Equal("beta", "2");
	}

	/// <summary>
	///     Verifies that a header at A1 followed by four data rows counts as five used-range rows.
	/// </summary>
	[Fact]
	public async Task RowCount_HeaderAtRow1WithFourDataRows_ReturnsFive()
	{
		using var workbook = await CreateAndOpenAsync("header-at-a1.xlsx", new Dictionary<string, string>
		{
			["A1"] = "Name",
			["A2"] = "one",
			["A3"] = "two",
			["A4"] = "three",
			["A5"] = "four",
		});
		var worksheet = workbook.Worksheets.Single();

		worksheet.RowCount.Should().Be(5);
		worksheet.GetRowValues(1).Should().Equal("Name");
	}

	/// <summary>
	///     Verifies that a used range starting at column C reports only its three used columns and that
	///     <see cref="Worksheet.GetRowValues" /> returns exactly that many cells.
	/// </summary>
	[Fact]
	public async Task ColumnCount_UsedRangeStartingAtColumnC_CountsOnlyUsedColumns()
	{
		using var workbook = await CreateAndOpenAsync("columns-at-c.xlsx", new Dictionary<string, string>
		{
			["C1"] = "First",
			["D1"] = "Second",
			["E1"] = "Third",
			["C2"] = "a",
			["D2"] = "b",
			["E2"] = "c",
		});
		var worksheet = workbook.Worksheets.Single();

		worksheet.ColumnCount.Should().Be(3);
		worksheet.GetRowValues(1).Should().Equal("First", "Second", "Third");
		worksheet.GetRowValues(2).Should().Equal("a", "b", "c");
	}

	/// <summary>
	///     Verifies that a completely empty worksheet reports no rows or columns and that its first row reads
	///     as empty instead of throwing.
	/// </summary>
	[Fact]
	public async Task EmptyWorksheet_CountsAndFirstRow_AreEmpty()
	{
		using var workbook = await CreateAndOpenAsync("empty.xlsx", new Dictionary<string, string>());
		var worksheet = workbook.Worksheets.Single();

		worksheet.RowCount.Should().Be(0);
		worksheet.ColumnCount.Should().Be(0);
		worksheet.GetRowValues(1).Should().BeEmpty();
	}

	/// <summary>
	///     Creates a one-sheet workbook in a temp folder, fills it with the given cells, then opens it
	///     read-only through the production opener.
	/// </summary>
	/// <param name="fileName">The file name to create inside the test's temp folder.</param>
	/// <param name="cells">The text of each cell, by reference.</param>
	/// <returns>The opened read-only workbook, owned by the caller.</returns>
	private async Task<Workbook> CreateAndOpenAsync(string fileName, IReadOnlyDictionary<string, string> cells)
	{
		Directory.CreateDirectory(_folder);

		var path = Path.Combine(_folder, fileName);
		TestWorkbooks.Create(path, cells);

		return await new ExcelWorkbookService()
			.OpenWorkbookAsync(new WorkbookIdentifier(path), TestContext.Current.CancellationToken)
			.ConfigureAwait(false);
	}
}
