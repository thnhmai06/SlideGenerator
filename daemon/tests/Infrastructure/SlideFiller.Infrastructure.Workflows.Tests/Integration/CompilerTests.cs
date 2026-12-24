/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows.Tests
 * File: CompilerTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using DocumentFormat.OpenXml.Packaging;
using FluentAssertions;
using SlideFiller.Application.Documents.Ports;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Generation.Services;
using SlideFiller.Application.Storage.Ports;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Domain.Generation.Pictures;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Infrastructure.Documents.Tests.Integration;
using SlideFiller.Shared;
using Xunit;

namespace SlideFiller.Infrastructure.Workflows.Tests.Integration;

/// <summary>Tests of compiling a request against real workbooks, presentations and folders.</summary>
public sealed class CompilerTests : IAsyncDisposable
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

	private Task<IReadOnlyList<CompiledWorksheet>> CompileAsync(params Mapping[] mappings)
	{
		return CompileAsync(_files.Request(mappings));
	}

	private async Task<IReadOnlyList<CompiledWorksheet>> CompileAsync(GenerationRequest request)
	{
		return (await _harness.Service<ICompiler>().CompileAsync(request, Ct)).Worksheets;
	}

	private async Task<CompiledWorksheet> CompileOneAsync(WorksheetSource source)
	{
		return (await CompileAsync(_files.Map(source))).Should().ContainSingle().Subject;
	}

	/// <summary>Each chosen worksheet gives an item, in recipe order, and nothing is created.</summary>
	[Fact]
	public async Task CompileAsync_GoodRequest_ListsOutputsAndCreatesNothing()
	{
		var book = _files.Workbook("book.xlsx", ("B", 2), ("A", 5));
		var before = Directory.GetFileSystemEntries(_files.Root);

		var sheets = await CompileAsync(_files.Map(CompileFiles.Source(book, "B"),
			CompileFiles.Source(book, "A", new IndexRangeFilter(2, 4))));

		sheets.Select(job => (job.Workbook, job.Worksheet, job.Rows))
			.Should().Equal((book, "B", 2), (book, "A", 3));
		sheets.Select(job => job.Presentation).Should().Equal(Path.Combine(_files.Output, "book", "B.pptx"),
			Path.Combine(_files.Output, "book", "A.pptx"));
		sheets.SelectMany(job => job.Problems.Concat(job.Warnings)).Should().BeEmpty();
		Directory.GetFileSystemEntries(_files.Root).Should().BeEquivalentTo(before);
	}

	/// <summary>A slide show is written as <c>.ppsx</c>.</summary>
	[Fact]
	public async Task CompileAsync_SlideShow_NamesPpsx()
	{
		var book = _files.Workbook("book.xlsx", ("A", 1));

		var sheets = await CompileAsync(_files.Request(_files.Map(CompileFiles.Source(book, "A"))) with
		{
			PresentationType = ResultType.Ppsx
		});

		sheets.Single().Presentation.Should().EndWith("A.ppsx");
	}

	/// <summary>A workbook that cannot be opened blocks, and its records are unknown.</summary>
	[Fact]
	public async Task CompileAsync_UnusableWorkbook_ReportsWhy()
	{
		var missing = Path.Combine(_files.Root, "none.xlsx");
		var corrupt = _files.Write("corrupt.xlsx", "not a workbook");
		var secret = _files.Copy("formats/People-protected.xlsx");
		var locked = _files.Workbook("locked.xlsx", ("A", 1));
		using var held = new FileStream(locked, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

		var sheets = await CompileAsync(_files.Map(CompileFiles.Source(missing, "A"), CompileFiles.Source(corrupt, "A"),
			CompileFiles.Source(secret, "A"), CompileFiles.Source(secret, "A", password: "wrong"),
			CompileFiles.Source(locked, "A")));

		sheets.Select(job => job.Rows).Should().AllSatisfy(records => records.Should().BeNull());
		sheets.Select(job => job.Problems.Should().ContainSingle().Subject).Should().Equal(
			new WorkbookProblem.NotFound(missing), new WorkbookProblem.Corrupt(corrupt),
			new WorkbookProblem.PasswordRequired(secret), new WorkbookProblem.WrongPassword(secret),
			new WorkbookProblem.Locked(locked));
	}

	/// <summary>A missing worksheet and a filter that makes no sense block.</summary>
	[Fact]
	public async Task CompileAsync_BadWorksheet_ReportsEveryProblem()
	{
		var book = _files.Workbook("book.xlsx", ("A", 3));

		var job = await CompileOneAsync(CompileFiles.Source(book, "Gone", new IndexRangeFilter(3, 1)));

		job.Rows.Should().BeNull();
		job.Problems.Should().Equal(new WorksheetProblem.NotFound(book, "Gone"),
			new WorksheetProblem.InvalidRowFilter(book, "Gone"));
	}

	/// <summary>A worksheet without rows beside others warns and makes no file; its workbook keeps the name.</summary>
	[Fact]
	public async Task CompileAsync_OneEmptyWorksheet_WarnsAndMakesNoFile()
	{
		var book = _files.Workbook("book.xlsx", ("A", 0), ("B", 2));
		Directory.CreateDirectory(Path.Combine(_files.Root, "sub"));
		var twin = _files.Workbook(Path.Combine("sub", "book.xlsx"), ("A", 2));

		var sheets = await CompileAsync(_files.Map(CompileFiles.Source(book, "A"), CompileFiles.Source(book, "B"),
			CompileFiles.Source(twin, "A")));

		sheets[0].Problems.Should().BeEmpty();
		sheets[0].Warnings.Should().Equal(new WorksheetProblem.NoRows(book, "A"));
		sheets[0].Rows.Should().Be(0);
		sheets[0].Presentation.Should().Be(Path.Combine(_files.Output, "book", "A.pptx"));
		sheets[2].Presentation.Should().Be(Path.Combine(_files.Output, "book (1)", "A.pptx"));
	}

	/// <summary>A workbook none of whose chosen worksheets has a record blocks on each of them.</summary>
	[Fact]
	public async Task CompileAsync_AllWorksheetsEmpty_BlocksTheWorkbook()
	{
		var book = _files.Workbook("book.xlsx", ("A", 0), ("B", 2));

		var sheets = await CompileAsync(_files.Map(CompileFiles.Source(book, "A")),
			_files.Map(CompileFiles.Source(book, "B", new IndexRangeFilter(5, 9))));

		sheets.Should().AllSatisfy(job =>
		{
			job.Problems.Should().Equal(new WorkbookProblem.NoRows(book));
			job.Warnings.Should().BeEmpty();
		});
	}

	/// <summary>A missing worksheet does not count as one without records.</summary>
	[Fact]
	public async Task CompileAsync_EmptyBesideMissingWorksheet_WarnsOnly()
	{
		var book = _files.Workbook("book.xlsx", ("A", 0));

		var sheets = await CompileAsync(_files.Map(CompileFiles.Source(book, "A"), CompileFiles.Source(book, "Gone")));

		sheets[0].Warnings.Should().Equal(new WorksheetProblem.NoRows(book, "A"));
		sheets[0].Problems.Should().BeEmpty();
	}

	/// <summary>A template that cannot be used blocks.</summary>
	[Fact]
	public async Task CompileAsync_UnusableTemplate_ReportsWhy()
	{
		var book = CompileFiles.Source(_files.Workbook("book.xlsx", ("A", 1)), "A");
		var missing = Path.Combine(_files.Root, "none.pptx");
		var corrupt = _files.Write("corrupt.pptx", "not a presentation");
		var secret = Path.Combine(_files.Root, "secret.pptx");
		// An encrypted Office file is told by its container, whatever it was made from.
		File.Copy(_files.Copy("formats/People-protected.xlsx"), secret);
		var locked = _files.Copy("Template.pptx", "locked.pptx");
		using var held = new FileStream(locked, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

		var sheets = await CompileAsync(CompileFiles.Map(missing, 1, book), CompileFiles.Map(corrupt, 1, book),
			CompileFiles.Map(secret, 1, book), CompileFiles.Map(locked, 1, book),
			CompileFiles.Map(_files.Template, 99, book));

		sheets.Select(job => job.Problems.Should().ContainSingle().Subject).Should().Equal(
			new TemplateProblem.NotFound(missing), new TemplateProblem.Corrupt(corrupt),
			new TemplateProblem.PasswordProtected(secret), new TemplateProblem.Locked(locked),
			new TemplateProblem.InvalidSlide(_files.Template, 99));
	}

	/// <summary>A mapping that binds nothing the slide has blocks, whatever else it names.</summary>
	[Fact]
	public async Task CompileAsync_NothingBound_BlocksTheTemplate()
	{
		var mapping = _files.Map(CompileFiles.Source(_files.Workbook("book.xlsx", ("A", 1)), "A")) with
		{
			Texts = [new TextInstruction(new HashSet<string> { "Elsewhere" }, [new ColumnIdentifier("Provider")])],
			Images =
			[
				new ImageInstruction(new HashSet<ShapeIdentifier> { new("Nowhere") }, [],
					new ImageEditInstruction([]))
			]
		};

		var job = (await CompileAsync(mapping)).Single();

		job.Problems.Should().Equal(new TemplateProblem.NothingToReplace(_files.Template, 1));
	}

	/// <summary>A picture bound to a shape of the slide is something to replace.</summary>
	[Fact]
	public async Task CompileAsync_OnlyAShapeBound_HasNoProblem()
	{
		var layouts = _files.Copy("Layouts.pptx");
		var summary = (await _harness.Service<IPresentationService>()
			.SummarizePresentationAsync(new PresentationIdentifier(layouts), Ct)).Require();
		var slide = summary.Slides.First(candidate => candidate.Shapes.Count > 0);
		var mapping = CompileFiles.Map(layouts, slide.Slide,
			CompileFiles.Source(_files.Workbook("book.xlsx", ("A", 1)), "A")) with
		{
			Texts = [],
			Images =
			[
				new ImageInstruction(new HashSet<ShapeIdentifier> { new(slide.Shapes[0].Name) }, [],
					new ImageEditInstruction([]))
			]
		};

		(await CompileAsync(mapping)).Single().Problems.Should().BeEmpty();
	}

	/// <summary>A placeholder found only in the speaker notes counts when they are filled.</summary>
	[Fact]
	public async Task CompileAsync_OnlyANoteBound_CountsWhenNotesAreFilled()
	{
		File.Copy(Path.Combine("fixtures", "data", "Layouts.pptx"), _files.Template, true);
		var request = _files.Request(_files.Map(CompileFiles.Source(_files.Workbook("book.xlsx", ("A", 1)), "A")) with
		{
			Texts = [new TextInstruction(new HashSet<string> { "speech" }, [new ColumnIdentifier("Provider")])]
		});

		(await CompileAsync(request)).Single().Problems.Should()
			.Equal(new TemplateProblem.NothingToReplace(_files.Template, 1));
		(await CompileAsync(request with
			{
				Recipe = new Recipe([request.Recipe.Mappings.Single() with { FillNotes = true }])
			})).Single().Problems.Should().BeEmpty();
	}

	/// <summary>An output that exists warns; one that is also an input of any item blocks.</summary>
	[Fact]
	public async Task CompileAsync_ExistingOutputAndInput_ReportsBoth()
	{
		var book = _files.Workbook("book.xlsx", ("A", 1));
		var output = Path.Combine(_files.Output, "book", "A.pptx");
		Directory.CreateDirectory(Path.GetDirectoryName(output)!);
		File.Copy(_files.Template, output);

		var sheets = await CompileAsync(_files.Map(CompileFiles.Source(book, "A")),
			CompileFiles.Map(output, 1, CompileFiles.Source(_files.Workbook("other.xlsx", ("A", 1)), "A")));

		sheets[0].Problems.Should().Equal(new PresentationProblem.OverwritesInput(output));
		sheets[0].Warnings.Should().Equal(new PresentationProblem.WillOverwrite(output));
		sheets[1].Problems.Should().BeEmpty();
	}

	/// <summary>A missing fallback picture warns on every item of its mapping.</summary>
	[Fact]
	public async Task CompileAsync_MissingFallback_WarnsOnEveryItemOfTheMapping()
	{
		var book = _files.Workbook("book.xlsx", ("A", 1), ("B", 1));
		var fallback = Path.Combine(_files.Root, "none.png");
		var mapping = _files.Map(CompileFiles.Source(book, "A"), CompileFiles.Source(book, "B")) with
		{
			Images =
			[
				new ImageInstruction(new HashSet<ShapeIdentifier> { new("Photo") }, [], new ImageEditInstruction([]),
					fallback)
			]
		};

		var sheets = await CompileAsync(mapping);

		sheets.Should().HaveCount(2).And.AllSatisfy(job =>
		{
			job.Problems.Should().BeEmpty();
			job.Warnings.Should().Equal(new TemplateProblem.ShapeNotFound(_files.Template, 1, "Photo"),
				new FallbackNotFound(fallback));
		});
	}

	/// <summary>
	///     A worksheet used twice is numbered; a file already on disk is replaced, never passed over.
	/// </summary>
	[Fact]
	public async Task CompileAsync_SharedNames_NumbersTheLaterOnes()
	{
		var book = _files.Workbook("book.xlsx", ("A", 1));
		Directory.CreateDirectory(Path.Combine(_files.Output, "book"));
		File.Copy(_files.Template, Path.Combine(_files.Output, "book", "A (1).pptx"));

		var sheets = await CompileAsync(_files.Map(CompileFiles.Source(book, "A"), CompileFiles.Source(book, "A")));

		sheets.Select(job => Path.GetFileName(job.Presentation)).Should().Equal("A.pptx", "A (1).pptx");
		sheets[1].Warnings.OfType<PresentationProblem.WillOverwrite>().Should().ContainSingle();
	}

	/// <summary>A file where the folder should be, a relative folder and an invalid one cannot be written to.</summary>
	[Theory]
	[InlineData("file")]
	[InlineData("relative")]
	[InlineData("invalid")]
	public async Task CompileAsync_UnusableFolder_Blocks(string kind)
	{
		var folder = kind switch
		{
			"file" => Path.Combine(_files.Write("taken", "x"), "sub"),
			"relative" => "relative-out",
			_ => Path.Combine(_files.Root, "a\0b")
		};
		var request = _files.Request(_files.Map(CompileFiles.Source(_files.Workbook("book.xlsx", ("A", 1)), "A")))
			with
			{
				SaveFolder = folder
			};

		var job = (await CompileAsync(request)).Single();

		job.Problems.Should().Equal(new PresentationProblem.FolderNotWritable(Path.GetDirectoryName(job.Presentation)!));
	}

	/// <summary>A folder without write permission blocks, whether the output folder exists or not.</summary>
	[Fact]
	public async Task CompileAsync_ReadOnlyFolder_Blocks()
	{
		// Permissions of this kind do not exist on Windows and do not stop root.
		if (OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess) return;

		var locked = Directory.CreateDirectory(Path.Combine(_files.Root, "locked")).FullName;
		var request = _files.Request(_files.Map(CompileFiles.Source(_files.Workbook("book.xlsx", ("A", 1)), "A")))
			with
			{
				SaveFolder = locked
			};
		File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserExecute);
		try
		{
			(await CompileAsync(request)).Single().Problems.Should().ContainSingle()
				.Which.Should().BeOfType<PresentationProblem.FolderNotWritable>();
		}
		finally
		{
			File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
		}
	}

	/// <summary>Findings of the workbook, the template, the output and the pictures are all reported together.</summary>
	[Fact]
	public async Task CompileAsync_SeveralFindings_ReportsAll()
	{
		var missingBook = Path.Combine(_files.Root, "none.xlsx");
		var missingTemplate = Path.Combine(_files.Root, "none.pptx");
		var taken = _files.Write("taken", "x");
		var request = _files.Request(CompileFiles.Map(missingTemplate, 1, CompileFiles.Source(missingBook, "A")))
			with
			{
				SaveFolder = taken
			};

		var job = (await CompileAsync(request)).Single();

		job.Problems.Should().Equal(new WorkbookProblem.NotFound(missingBook),
			new TemplateProblem.NotFound(missingTemplate),
			new PresentationProblem.FolderNotWritable(Path.Combine(taken, "none")));
	}

	/// <summary>A file named by several worksheets and mappings is opened once.</summary>
	[Fact]
	public async Task CompileAsync_SharedFiles_OpensEachOnce()
	{
		var book = _files.Workbook("book.xlsx", ("A", 1), ("B", 1));
		var workbooks = new CountingWorkbooks(_harness.Service<IWorkbookService>());
		var presentations = new CountingPresentations(_harness.Service<IPresentationService>());
		var compiler = new Compiler(_harness.Runtime, workbooks, presentations, _harness.Service<IFileStore>());

		await compiler.CompileAsync(_files.Request(_files.Map(CompileFiles.Source(book, "A")),
			_files.Map(CompileFiles.Source(book, "B"), CompileFiles.Source(book, "A"))), Ct);

		workbooks.Opened.Should().Be(1);
		presentations.Opened.Should().Be(1);
	}

	private sealed class CountingWorkbooks(IWorkbookService inner) : IWorkbookService
	{
		private int _opened;

		public int Opened => _opened;

		public Task<Result<Workbook>> OpenWorkbookAsync(WorkbookIdentifier identifier, CancellationToken ct = default)
		{
			Interlocked.Increment(ref _opened);
			return inner.OpenWorkbookAsync(identifier, ct);
		}

		public Task<Result<WorkbookSummary>> SummarizeWorkbookAsync(WorkbookIdentifier identifier,
			CancellationToken ct = default)
		{
			throw new NotSupportedException();
		}

		public Task<Result<RowPreview>> PreviewRowsAsync(WorkbookIdentifier identifier, string worksheet,
			RowFilter filter, CancellationToken ct = default)
		{
			throw new NotSupportedException();
		}
	}

	private sealed class CountingPresentations(IPresentationService inner) : IPresentationService
	{
		private int _opened;

		public int Opened => _opened;

		public Task<Result<Presentation>> OpenPresentationAsync(PresentationIdentifier identifier,
			CancellationToken ct = default)
		{
			throw new NotSupportedException();
		}

		public Task<Result<ReadOnlyPresentation>> OpenPresentationReadOnlyAsync(PresentationIdentifier identifier,
			CancellationToken ct = default)
		{
			throw new NotSupportedException();
		}

		public Task<Result<PresentationSummary>> SummarizePresentationAsync(PresentationIdentifier identifier,
			CancellationToken ct = default)
		{
			Interlocked.Increment(ref _opened);
			return inner.SummarizePresentationAsync(identifier, ct);
		}
	}
}
