/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Generation.Tests
 * File: WorksheetRowsTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using NSubstitute;
using SlideGenerator.Application.Documents.Logic;
using SlideGenerator.Domain.Documents.Workbooks;
using Xunit;

namespace SlideGenerator.Application.Generation.Tests.Unit;

/// <summary>
///     Unit tests for <see cref="WorksheetRows.FilterColumns" /> and <see cref="WorksheetRows.ReadRows" />.
/// </summary>
public sealed class WorksheetRowsTests
{
	private static readonly Func<int, CancellationToken, Task> NoDelay = (_, _) => Task.CompletedTask;

	#region FilterColumns

	/// <summary>Verifies a null <c>usedColumns</c> leaves the header map untouched (same instance).</summary>
	[Fact]
	public void FilterColumns_NullUsedColumns_ReturnsTheSameMap()
	{
		var map = new Dictionary<ColumnIdentifier, int> { [new ColumnIdentifier("Name")] = 0 };

		var result = WorksheetRows.FilterColumns(map, null);

		result.Should().BeSameAs(map);
	}

	/// <summary>
	///     Verifies only the columns named in <c>usedColumns</c> survive, matched case-insensitively and keeping
	///     their original indexes.
	/// </summary>
	[Fact]
	public void FilterColumns_UsedColumnsSubset_KeepsOnlyThoseColumnsCaseInsensitively()
	{
		var map = new Dictionary<ColumnIdentifier, int>
		{
			[new ColumnIdentifier("Name")] = 0,
			[new ColumnIdentifier("City")] = 1,
			[new ColumnIdentifier("Photo")] = 2
		};
		IReadOnlySet<ColumnIdentifier> used = new HashSet<ColumnIdentifier>
		{
			new("name"),
			new("PHOTO")
		};

		var result = WorksheetRows.FilterColumns(map, used);

		result.Should().HaveCount(2);
		result[new ColumnIdentifier("name")].Should().Be(0);
		result[new ColumnIdentifier("photo")].Should().Be(2);
		result.Should().BeEquivalentTo(new Dictionary<ColumnIdentifier, int>
		{
			[new ColumnIdentifier("Name")] = 0,
			[new ColumnIdentifier("Photo")] = 2
		});
	}

	/// <summary>Verifies an empty <c>usedColumns</c> set yields an empty map.</summary>
	[Fact]
	public void FilterColumns_UsedColumnsEmpty_ReturnsEmptyMap()
	{
		var map = new Dictionary<ColumnIdentifier, int> { [new ColumnIdentifier("Name")] = 0 };

		var result = WorksheetRows.FilterColumns(map, new HashSet<ColumnIdentifier>());

		result.Should().BeEmpty();
	}

	#endregion

	#region ReadRows

	/// <summary>
	///     Verifies only the requested worksheet rows are read (each exactly once) and that every result element
	///     maps the header columns to that row's values, in <c>dataRows</c> order.
	/// </summary>
	[Fact]
	public void ReadRows_SelectedRows_ReadsEachWorksheetRowOnceAndMapsValues()
	{
		var worksheet = Substitute.For<ReadOnlyWorksheet>();
		worksheet.GetRowValues(2).Returns(new[] { "Alice", "Hanoi" });
		worksheet.GetRowValues(4).Returns(new[] { "Bob", "Saigon" });
		worksheet.GetRowValues(6).Returns(new[] { "Cara", "Danang" });
		var headerToIndex = new Dictionary<ColumnIdentifier, int>
		{
			[new ColumnIdentifier("Name")] = 0,
			[new ColumnIdentifier("City")] = 1
		};

		var result = WorksheetRows.ReadRows(worksheet, headerToIndex, [1, 3, 5]);

		result.Should().HaveCount(3);
		result[0][new ColumnIdentifier("Name")].Should().Be("Alice");
		result[0][new ColumnIdentifier("City")].Should().Be("Hanoi");
		result[1][new ColumnIdentifier("Name")].Should().Be("Bob");
		result[1][new ColumnIdentifier("City")].Should().Be("Saigon");
		result[2][new ColumnIdentifier("Name")].Should().Be("Cara");
		result[2][new ColumnIdentifier("City")].Should().Be("Danang");
		result.Should().OnlyContain(row => row.Count == headerToIndex.Count);
		worksheet.Received(1).GetRowValues(2);
		worksheet.Received(1).GetRowValues(4);
		worksheet.Received(1).GetRowValues(6);
		worksheet.DidNotReceive().GetRowValues(3);
		worksheet.DidNotReceive().GetRowValues(5);
	}

	/// <summary>Verifies a row shorter than the header map reads missing cells as empty strings.</summary>
	[Fact]
	public void ReadRows_ShortRow_FillsMissingCellsWithEmptyString()
	{
		var worksheet = Substitute.For<ReadOnlyWorksheet>();
		worksheet.GetRowValues(2).Returns(new[] { "Alice" });
		var headerToIndex = new Dictionary<ColumnIdentifier, int>
		{
			[new ColumnIdentifier("Name")] = 0,
			[new ColumnIdentifier("City")] = 1
		};

		var result = WorksheetRows.ReadRows(worksheet, headerToIndex, [1]);

		result.Should().ContainSingle();
		result[0][new ColumnIdentifier("Name")].Should().Be("Alice");
		result[0][new ColumnIdentifier("City")].Should().BeEmpty();
	}

	/// <summary>Verifies no requested data rows means an empty result and no worksheet access at all.</summary>
	[Fact]
	public void ReadRows_NoDataRows_ReturnsEmptyListWithoutReadingTheWorksheet()
	{
		var worksheet = Substitute.For<ReadOnlyWorksheet>();
		var headerToIndex = new Dictionary<ColumnIdentifier, int> { [new ColumnIdentifier("Name")] = 0 };

		var result = WorksheetRows.ReadRows(worksheet, headerToIndex, []);

		result.Should().BeEmpty();
		worksheet.DidNotReceive().GetRowValues(Arg.Any<int>());
	}

	/// <summary>Spaces around a header, in the sheet or in the recipe, do not hide the column.</summary>
	[Fact]
	public void ReadRows_HeaderWithOuterSpaces_IsFoundByTrimmedName()
	{
		var worksheet = Substitute.For<ReadOnlyWorksheet>();
		worksheet.GetRowValues(1).Returns(new[] { " Name ", "City" });
		worksheet.GetRowValues(2).Returns(new[] { "Alice", "Hue" });
		IReadOnlySet<ColumnIdentifier> used = new HashSet<ColumnIdentifier> { new("Name"), new("City ") };

		var columns = WorksheetRows.FilterColumns(WorksheetRows.BuildHeaderToIndexMap(worksheet), used);
		var row = WorksheetRows.ReadRows(worksheet, columns, [1])[0];

		row[new ColumnIdentifier("Name")].Should().Be("Alice");
		row[new ColumnIdentifier("City ")].Should().Be("Hue");
	}

	#endregion
}