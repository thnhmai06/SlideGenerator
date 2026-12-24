/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows.Tests
 * File: NameAndRowTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideFiller.Application.Generation.Messages;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Generation.Services;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Domain.Generation.Recipes;
using Xunit;

namespace SlideFiller.Infrastructure.Workflows.Tests.Integration;

/// <summary>Tests of names, row numbers and missing names against real files.</summary>
public sealed class NameAndRowTests : IAsyncDisposable
{
	private readonly CompileFiles _files = new();
	private readonly WorkflowTestHarness _harness = new();

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	/// <inheritdoc />
	public async ValueTask DisposeAsync()
	{
		await _harness.DisposeAsync();
		_files.Dispose();
	}

	private Task<Compilation> CompileAsync(Mapping mapping)
	{
		return _harness.Service<ICompiler>().CompileAsync(_files.Request(mapping), Ct);
	}

	/// <summary>Equal workbook and worksheet names are numbered, past a file really called so.</summary>
	[Fact]
	public async Task CompileAsync_EqualNames_AreNumbered()
	{
		Directory.CreateDirectory(Path.Combine(_files.Root, "a"));
		Directory.CreateDirectory(Path.Combine(_files.Root, "b"));
		var first = _files.Workbook(Path.Combine("a", "X.xlsx"), ("A", 1));
		var second = _files.Workbook(Path.Combine("b", "x.xlsx"), ("A", 1));
		var real = _files.Workbook("X (1).xlsx", ("A", 1));

		var sheets = (await CompileAsync(_files.Map(CompileFiles.Source(first, "A"),
			CompileFiles.Source(first, "A"), CompileFiles.Source(second, "A"),
			CompileFiles.Source(real, "A")))).Worksheets;

		sheets.Select(sheet => $"{sheet.WorkbookName}/{sheet.Name}").Should()
			.Equal("X/A", "X/A (1)", "x (2)/A", "X (1)/A");
		sheets.Select(sheet => sheet.Presentation).Should().OnlyHaveUniqueItems();
	}

	/// <summary>A row keeps its number in the worksheet when a filter leaves rows before it out.</summary>
	[Fact]
	public async Task Run_FilteredRows_AreNumberedAsInTheWorksheet()
	{
		var book = _files.Workbook("book.xlsx", ("A", 25));
		var request = _files.Request(_files.Map(CompileFiles.Source(book, "A", new IndexRangeFilter(10, 20))));

		var run = (await _harness.Service<IGenerator>().RunAsync(request)).Require();
		await _harness.IdleAsync();

		_harness.Events.All.OfType<RowProgressed>().Where(row => row.Status == RowStatus.Done)
			.Select(row => (row.Row, row.Slide)).Should()
			.Equal(Enumerable.Range(1, 11).Select(slide => (slide + 9, (int?)slide)));
		_harness.Announced(run).SelectMany(line => line.At).Where(at => at.Key == "row")
			.Select(at => Convert.ToInt32(at.Value)).Distinct().Should().Equal(Enumerable.Range(10, 11));
	}

	private Mapping AllMissing()
	{
		var book = _files.Write("twice.csv", "Provider,Provider\na,b\nc,d\n");
		var source = CompileFiles.Source(book, "twice");
		var text = new TextInstruction(new HashSet<string> { "Nope" },
			[new ColumnIdentifier("Gone"), new ColumnIdentifier("Provider")]);
		return _files.Map(source) with
		{
			Texts = [text, text, new TextInstruction(new HashSet<string> { "Provider" }, [new ColumnIdentifier("Provider")])],
			Images =
			[
				new ImageInstruction(new HashSet<ShapeIdentifier> { new("Ghost") }, [new ColumnIdentifier("Gone")],
					new ImageEditInstruction([]), null)
			]
		};
	}

	private static readonly Type[] Missing =
	[
		typeof(WorksheetProblem.ColumnNotFound), typeof(WorksheetProblem.DuplicateColumn),
		typeof(TemplateProblem.ShapeNotFound), typeof(TemplateProblem.PlaceholderNotFound)
	];

	/// <summary>Each missing name is warned of once and blocks nothing.</summary>
	[Fact]
	public async Task CompileAsync_MissingNames_WarnsOnceOfEach()
	{
		var sheet = (await CompileAsync(AllMissing())).Worksheets.Should().ContainSingle().Subject;

		sheet.Problems.Should().BeEmpty();
		sheet.Warnings.Select(warning => warning.GetType()).Should().BeEquivalentTo(Missing);
	}

	/// <summary>A run tells of the same names, and going on after a pause counts none twice.</summary>
	[Fact]
	public async Task Run_MissingNamesAndAPause_CountsEachOnce()
	{
		_harness.PauseAfter(1);
		var run = (await _harness.Service<IGenerator>().RunAsync(_files.Request(AllMissing()))).Require();
		await _harness.IdleAsync();

		_harness.Runtime.Resume([run]);
		await _harness.IdleAsync();

		var job = _harness.Runtime.All.Single().Jobs.Single();
		job.Error.Should().BeNull();
		_harness.Runtime.List().Single().Jobs.Single().Warnings.Should().Be(Missing.Length);
		_harness.Announced(run).Select(line => line.Content?.GetType()).Where(Missing.Contains).Should()
			.BeEquivalentTo(Missing);
	}
}
