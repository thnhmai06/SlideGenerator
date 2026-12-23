/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows.Tests
 * File: GeneratorTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Generation.Services;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Shared;
using Xunit;

namespace SlideFiller.Infrastructure.Workflows.Tests.Integration;

/// <summary>Tests of starting runs from requests against the real runtime.</summary>
public sealed class GeneratorTests : IAsyncDisposable
{
	private readonly CompileFiles _files = new();
	private readonly WorkflowTestHarness _harness = new();

	private IGenerator Generator => _harness.Service<IGenerator>();

	/// <inheritdoc />
	public async ValueTask DisposeAsync()
	{
		await _harness.DisposeAsync();
		_files.Dispose();
	}

	/// <summary>A request without problems starts one run, with a job for each worksheet that has records.</summary>
	[Fact]
	public async Task RunAsync_GoodRequest_StartsTheWorksheetsWithRecords()
	{
		var book = _files.Workbook("book.xlsx", ("A", 1), ("B", 0), ("C", 1));
		var request = _files.Request(_files.Map(CompileFiles.Source(book, "A"), CompileFiles.Source(book, "B"),
			CompileFiles.Source(book, "C")));

		var run = (await Generator.RunAsync(request)).Require();
		await _harness.IdleAsync();

		var workflow = _harness.Find(run.Workflow).Should().BeOfType<GenerationWorkflow>().Subject;
		workflow.Slides.Select(job => job.Output.Source.Worksheet.Name).Should().Equal("A", "C");
		workflow.Slides.Select(job => job.Output.WorkbookId).Distinct().Should().ContainSingle()
			.Which.Should().NotBeEmpty();
		File.Exists(Path.Combine(_files.Output, "book", "A.pptx")).Should().BeTrue();
		File.Exists(Path.Combine(_files.Output, "book", "B.pptx")).Should().BeFalse();
	}

	/// <summary>A request with a problem starts nothing and answers with every item.</summary>
	[Fact]
	public async Task RunAsync_Problem_StartsNothing()
	{
		var book = _files.Workbook("book.xlsx", ("A", 1));
		var request = _files.Request(_files.Map(CompileFiles.Source(book, "A"), CompileFiles.Source(book, "Gone")));

		var run = await Generator.RunAsync(request);

		run.Problem.Should().BeOfType<CompileFailed>().Which.Jobs.Should().HaveCount(2);
		_harness.Runtime.All.Should().BeEmpty();
	}

	/// <summary>Of many runs onto one output at the same time, exactly one starts.</summary>
	[Fact]
	public async Task RunAsync_ParallelRunsOntoOneOutput_StartsOne()
	{
		var request = _files.Request(_files.Map(CompileFiles.Source(_files.Workbook("book.xlsx", ("A", 1)), "A")));
		// The old result stays open elsewhere, so the run that starts cannot finish and keeps its output name.
		var output = Path.Combine(_files.Output, "book", "A.pptx");
		Directory.CreateDirectory(Path.GetDirectoryName(output)!);
		File.Copy(_files.Template, output);
		using var held = new FileStream(output, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

		var runs = await Task.WhenAll(Enumerable.Range(0, 20)
			.Select(_ => Task.Run(() => Generator.RunAsync(request))));
		await _harness.IdleAsync();

		runs.Count(run => run.Value is not null).Should().Be(1);
		runs.Where(run => run.Value is null).Should().AllSatisfy(run =>
			run.Problem.Should().BeOfType<CompileFailed>().Which.Jobs.Single().Problems.Should()
				.Equal(new OutputProblem.UsedByAnotherRun(output)));
		_harness.Runtime.All.Should().ContainSingle();
	}
}
