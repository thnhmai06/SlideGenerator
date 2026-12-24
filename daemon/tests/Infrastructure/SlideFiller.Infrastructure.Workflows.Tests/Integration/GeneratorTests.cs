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

using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using FluentAssertions;
using SlideFiller.Domain.Workflows.Workflows;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Generation.Services;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Infrastructure.Documents.Tests.Integration;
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

		var workflow = _harness.Find(run).Should().BeOfType<GenerationRun>().Subject;
		workflow.Worksheets.Select(job => job.Plan.Source.Worksheet.Name).Should().Equal("A", "C");
		workflow.Worksheets.Select(job => job.Name).Should().Equal("book/A", "book/C");
		File.Exists(Path.Combine(_files.Output, "book", "A.pptx")).Should().BeTrue();
		File.Exists(Path.Combine(_files.Output, "book", "B.pptx")).Should().BeFalse();
	}

	/// <summary>
	///     The notes of the template are on every slide, each with the data of its own record when that is asked for and as
	///     written when not. Its comments are on none.
	/// </summary>
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task RunAsync_Notes_AreFilledOnlyWhenAskedFor(bool fill)
	{
		File.Copy(Path.Combine("fixtures", "data", "Layouts.pptx"), _files.Template, true);
		using (var template = PresentationDocument.Open(_files.Template, true))
		{
			CommentedTemplate.AddModern(template);
		}

		var book = _files.Workbook("book.xlsx", ("A", 2));
		var request = _files.Request(_files.Map(CompileFiles.Source(book, "A")) with
		{
			Texts = [new TextInstruction(new HashSet<string> { "name" }, [new ColumnIdentifier("Provider")])],
			FillNotes = fill
		});

		(await Generator.RunAsync(request with { PresentationType = ResultType.Ppsx })).Require();
		await _harness.IdleAsync();

		_harness.Runtime.All.Single().Jobs.Single().Error.Should().BeNull();
		using var made = PresentationDocument.Open(Path.Combine(_files.Output, "book", "A.ppsx"), false);
		made.DocumentType.Should().Be(PresentationDocumentType.Slideshow);
		var slides = CommentedTemplate.Slides(made).Select(slide => slide.Part).ToList();
		slides.Should().HaveCount(2);
		for (var i = 0; i < 2; i++)
		{
			slides[i].NotesSlidePart!.NotesSlide!.InnerText.Should()
				.Contain(fill ? $"Say {{{{speech}}}} to P{i + 2}" : "Say {{speech}} to {{name}}");
			slides[i].Slide!.InnerText.Should().Contain($"P{i + 2}").And.NotContain("{{name}}");
			slides[i].GetPartsOfType<PowerPointCommentPart>().Should().BeEmpty();
		}
	}

	/// <summary>Of the mappings of one request, only the one that asks for it has its notes filled.</summary>
	[Fact]
	public async Task RunAsync_NotesAskedByOneMapping_FillsOnlyItsPresentation()
	{
		File.Copy(Path.Combine("fixtures", "data", "Layouts.pptx"), _files.Template, true);
		var book = _files.Workbook("book.xlsx", ("A", 1), ("B", 1));
		IReadOnlyList<TextInstruction> texts =
			[new TextInstruction(new HashSet<string> { "name" }, [new ColumnIdentifier("Provider")])];

		(await Generator.RunAsync(_files.Request(
			_files.Map(CompileFiles.Source(book, "A")) with { Texts = texts, FillNotes = true },
			_files.Map(CompileFiles.Source(book, "B")) with { Texts = texts }))).Require();
		await _harness.IdleAsync();

		Notes("A").Should().Contain("Say {{speech}} to P2");
		Notes("B").Should().Contain("Say {{speech}} to {{name}}");

		string Notes(string sheet)
		{
			using var made = PresentationDocument.Open(Path.Combine(_files.Output, "book", $"{sheet}.pptx"), false);
			return CommentedTemplate.Slides(made).Single().Part.NotesSlidePart!.NotesSlide!.InnerText;
		}
	}

	/// <summary>A request with a problem starts nothing and answers with every item.</summary>
	[Fact]
	public async Task RunAsync_Problem_StartsNothing()
	{
		var book = _files.Workbook("book.xlsx", ("A", 1));
		var request = _files.Request(_files.Map(CompileFiles.Source(book, "A"), CompileFiles.Source(book, "Gone")));

		var run = await Generator.RunAsync(request);

		run.Problem.Should().BeOfType<CompileFailed>().Which.Worksheets.Should().HaveCount(2);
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
			run.Problem.Should().BeOfType<CompileFailed>().Which.Worksheets.Single().Problems.Should()
				.Equal(new PresentationProblem.UsedByAnotherRun(output)));
		_harness.Runtime.All.Should().ContainSingle();
	}

	/// <summary>Of two clients that ask for one name at once, exactly one gets the run.</summary>
	[Fact]
	public async Task RunAsync_SameNameAtOnce_OneIsRefused()
	{
		var book = _files.Workbook("book.xlsx", ("A", 1));
		var request = _files.Request(_files.Map(CompileFiles.Source(book, "A")));

		var results = await Task.WhenAll(Generator.RunAsync(request),
			Generator.RunAsync(request with { Name = "RUN" }));
		await _harness.IdleAsync();

		results.Should().ContainSingle(result => result.Problem == null);
		results.Single(result => result.Problem != null).Problem.Should().BeOfType<CompileFailed>()
			.Which.Problems.Should().ContainSingle().Which.Should().BeOfType<GenerationProblem.NameTaken>();
	}
}
