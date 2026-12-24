/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents.Tests
 * File: WorkbookFormatTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text;
using FluentAssertions;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Infrastructure.Documents.Services;
using Xunit;

namespace SlideFiller.Infrastructure.Documents.Tests.Integration;

/// <summary>Every supported file format reads as the same two-column table.</summary>
[Trait("Category", "Integration")]
public sealed class WorkbookFormatTests
{
	private static readonly string[][] People = [["Name", "Age"], ["An", "20"], ["Bình", "31"]];

	/// <summary>The real fixtures read as the people table.</summary>
	[Theory]
	[InlineData("People.xls", null)]
	[InlineData("People.xlsx", null)]
	[InlineData("People.xltx", null)]
	[InlineData("People-protected.xlsx", "secret")]
	public async Task OpenWorkbookAsync_RealFile_ReadsThePeople(string file, string? password)
	{
		var identifier = new WorkbookIdentifier(Path.Combine("fixtures", "data", "formats", file), password);

		using var workbook = await Open(identifier);

		var sheet = workbook.Worksheets.Single();
		sheet.Name.Should().Be("People");
		Rows(sheet).Should().BeEquivalentTo(People, options => options.WithStrictOrdering());
	}

	/// <summary>A binary workbook opens. The fixture comes from the tests of ExcelDataReader (MIT license).</summary>
	[Fact]
	public async Task OpenWorkbookAsync_BinaryWorkbook_ReadsTheCells()
	{
		using var workbook =
			await Open(new WorkbookIdentifier(Path.Combine("fixtures", "data", "formats", "10x10.xlsb")));

		workbook.Worksheets.First().GetCellValue(1, 1).Should().Be("col1");
	}

	/// <summary>A protected file cannot be read without its password.</summary>
	[Fact]
	public async Task OpenWorkbookAsync_ProtectedWithoutPassword_Throws()
	{
		var identifier = new WorkbookIdentifier(Path.Combine("fixtures", "data", "formats", "People-protected.xlsx"));

		var open = () => Open(identifier);

		await open.Should().ThrowAsync<Exception>();
	}

	/// <summary>A hash sign in every cell of a one-column file is part of the text, not a separator.</summary>
	[Fact]
	public async Task OpenWorkbookAsync_HashInEveryCell_KeepsIt()
	{
		var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.csv");
		await File.WriteAllLinesAsync(path, ["Code", "A-1#", "A-2#"], TestContext.Current.CancellationToken);
		try
		{
			using var workbook = await Open(new WorkbookIdentifier(path));
			Rows(workbook.Worksheets.Single()).SelectMany(row => row).Should().Equal("Code", "A-1#", "A-2#");
		}
		finally
		{
			File.Delete(path);
		}
	}

	/// <summary>CSV and TSV read as one sheet named after the file.</summary>
	[Theory]
	[InlineData("people.csv", ",", null)]
	[InlineData("people.csv", ";", ";")]
	[InlineData("people.tsv", "\t", null)]
	public async Task OpenWorkbookAsync_TextFile_ReadsThePeople(string file, string separator, string? declared)
	{
		var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + file);
		await File.WriteAllLinesAsync(path, People.Select(row => string.Join(separator, row)),
			new UTF8Encoding(false), TestContext.Current.CancellationToken);
		try
		{
			using var workbook = await Open(new WorkbookIdentifier(path, Separator: declared));

			var sheet = workbook.Worksheets.Single();
			sheet.Name.Should().Be(Path.GetFileNameWithoutExtension(path));
			Rows(sheet).Should().BeEquivalentTo(People, options => options.WithStrictOrdering());
		}
		finally
		{
			File.Delete(path);
		}
	}

	/// <summary>A workbook that can hold macros is refused.</summary>
	[Theory]
	[InlineData(".xlsm")]
	[InlineData(".xltm")]
	public async Task OpenWorkbookAsync_MacroFile_Throws(string extension)
	{
		var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + extension);
		File.Copy(Path.Combine("fixtures", "data", "formats", "People.xlsx"), path);
		try
		{
			var open = () => Open(new WorkbookIdentifier(path));

			await open.Should().ThrowAsync<ArgumentException>();
		}
		finally
		{
			File.Delete(path);
		}
	}

	private static async Task<Workbook> Open(WorkbookIdentifier identifier)
	{
		return (await new ExcelWorkbookService().OpenWorkbookAsync(identifier, TestContext.Current.CancellationToken)).Require();
	}

	private static List<IReadOnlyList<string>> Rows(Worksheet sheet)
	{
		return Enumerable.Range(1, sheet.RowCount).Select(sheet.GetRowValues).ToList();
	}
}