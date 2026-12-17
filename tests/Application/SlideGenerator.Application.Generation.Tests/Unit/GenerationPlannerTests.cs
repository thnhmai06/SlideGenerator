/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Generation.Tests
 * File: GenerationPlannerTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SlideGenerator.Application.Cloud.Ports;
using SlideGenerator.Application.Documents.Ports;
using SlideGenerator.Application.Generation.Logic;
using SlideGenerator.Application.Generation.Models;
using SlideGenerator.Application.Generation.Persistence;
using SlideGenerator.Application.Generation.Services;
using SlideGenerator.Application.Images.Ports;
using SlideGenerator.Application.Images.Services;
using SlideGenerator.Application.Settings.Ports;
using SlideGenerator.Application.Storage.Ports;
using SlideGenerator.Application.Workflows.Models;
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Domain.Workflows.Workflows;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Domain.Documents.Workbooks;
using SlideGenerator.Domain.Generation.Jobs;
using SlideGenerator.Domain.Generation.Recipes;
using SlideGenerator.Infrastructure.Storage.Services;
using Xunit;

namespace SlideGenerator.Application.Generation.Tests.Unit;

/// <summary>
///     Tests of <see cref="GenerationPlanner" />: what a request plans into, what blocks it, and that it starts
///     exactly one workflow when nothing does. The runtime is real; the workbook is never read because the jobs
///     it starts wait for cancellation.
/// </summary>
public sealed class GenerationPlannerTests : IDisposable
{
	private readonly GenerationPlanner _planner;
	private readonly IRecipeRepository _recipes = Substitute.For<IRecipeRepository>();
	private readonly Runtime _runtime;
	private bool _sourceInUse;

	private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"sg-planner-tests-{Guid.NewGuid():N}");

	/// <summary>Creates the planner over a real runtime and a temp folder with empty input files.</summary>
	public GenerationPlannerTests()
	{
		Directory.CreateDirectory(_tempDir);
		foreach (var name in new[] { "data.xlsx", "a.pptx", "b.pptx", "template.pptx" })
			File.WriteAllBytes(Path.Combine(_tempDir, name), []);

		var files = new LocalFileStore();
		var workbooks = Substitute.For<IWorkbookService>();
		workbooks.OpenWorkbookAsync(Arg.Any<WorkbookIdentifier>(), Arg.Any<CancellationToken>())
			.Returns(async call =>
			{
				if (_sourceInUse) throw new IOException("in use");
				await Task.Delay(Timeout.Infinite, call.ArgAt<CancellationToken>(1));
				return null!;
			});
		var services = new SlideServices(workbooks, Substitute.For<IPresentationService>(), files,
			new TextComposer(Substitute.For<ITemplateEngine>()), Substitute.For<ICropper>(),
			Substitute.For<IImageLoader>(), Substitute.For<IEventPublisher>());
		var workspace = Substitute.For<IWorkspace>();
		workspace.TempRoot.Returns(Path.Combine(_tempDir, "cache"));
		var caches = new ImageCacheFactory(files, Substitute.For<ICloudClient>(), Substitute.For<IImageLoader>(),
			Substitute.For<IHttpClientFactory>(), Substitute.For<ISettingProvider>(), workspace,
			NullLoggerFactory.Instance);
		var codec = Substitute.For<IStateCodec>();
		codec.Write(Arg.Any<GenerationInput>()).Returns("{}");
		codec.Write(Arg.Any<SlideJobState>()).Returns("{}");
		var factory = new GenerationWorkflowFactory(codec, services, caches);
		var context = new WorkflowContext(TimeProvider.System, Substitute.For<IWorkflowStore>(), codec,
			Substitute.For<IEventPublisher>(), new JobGate(() => 5), _ => NullLoggerFactory.Instance, _ => { });
		_runtime = new Runtime(context, [factory], NullLogger<Runtime>.Instance);
		_planner = new GenerationPlanner(_recipes, _runtime, factory, files, NullLogger<GenerationPlanner>.Instance);
	}

	/// <summary>Row filters that select nothing by construction, regardless of the worksheet's row count.</summary>
	public static TheoryData<RowFilter> InvalidRowFilters => new()
	{
		new IndexRangeFilter(0, 5),
		new IndexRangeFilter(5, 2),
		new PartitionBlockFilter(0, 0),
		new PartitionBlockFilter(3, 3),
		new PartitionBlockFilter(-1, 2)
	};

	/// <summary>Stops what the tests started and deletes the temp folder.</summary>
	public void Dispose()
	{
		foreach (var workflow in _runtime.All)
			_runtime.DeleteAsync(workflow.Id).GetAwaiter().GetResult();

		if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true);
	}

	private string TempPath(params string[] parts)
	{
		return Path.Combine([_tempDir, .. parts]);
	}

	private Request RequestFor()
	{
		return new Request(1, "Test", PresentationType.Pptx, _tempDir);
	}

	private static Mapping MappingOf(string workbook, string sheet, string template, int slide = 1,
		RowFilter? filter = null)
	{
		return new Mapping(
			[new WorksheetSource(new WorkbookIdentifier(workbook), new WorksheetIdentifier(sheet), null, filter)],
			new PresentationSource(new PresentationIdentifier(template), new SlideIdentifier(1) { Index = slide }),
			[], []);
	}

	private void SetupRecipe(params Mapping[] mappings)
	{
		_recipes.GetAsync(1, Arg.Any<CancellationToken>())
			.Returns(new RecipeEntry(1, "Test", new Recipe(mappings), DateTimeOffset.UtcNow, DateTimeOffset.UtcNow));
	}

	/// <summary>A mapping with several sources plans one output per source.</summary>
	[Fact]
	public async Task PreviewAsync_MappingWithTwoSources_PlansOneOutputPerSource()
	{
		var template = new PresentationSource(new PresentationIdentifier(TempPath("template.pptx")),
			new SlideIdentifier(1));
		SetupRecipe(new Mapping(
		[
			new WorksheetSource(new WorkbookIdentifier(TempPath("data.xlsx")), new WorksheetIdentifier("A")),
			new WorksheetSource(new WorkbookIdentifier(TempPath("data.xlsx")), new WorksheetIdentifier("B"))
		], template, [], []));

		var planned = await _planner.PreviewAsync(RequestFor(), TestContext.Current.CancellationToken);

		planned.Select(job => job.Worksheet).Should().Equal(new WorksheetIdentifier("A"), new WorksheetIdentifier("B"));
		planned.Should().OnlyContain(job => !job.IsBlocked && job.ConflictKind == ConflictKind.None);
	}

	/// <summary>An empty recipe plans nothing.</summary>
	[Fact]
	public async Task PreviewAsync_EmptyRecipe_ReturnsEmptyList()
	{
		SetupRecipe();

		var planned = await _planner.PreviewAsync(RequestFor(), TestContext.Current.CancellationToken);

		planned.Should().BeEmpty();
	}

	/// <summary>
	///     Outputs with the same name are numbered in recipe order, ignoring case, and a number never takes the name
	///     that another sheet has by itself.
	/// </summary>
	[Theory]
	[InlineData(new[] { "A", "A", "A" }, new[] { "A.pptx", "A (1).pptx", "A (2).pptx" })]
	[InlineData(new[] { "A", "a" }, new[] { "A.pptx", "a (1).pptx" })]
	[InlineData(new[] { "A", "A", "A (1)" }, new[] { "A.pptx", "A (2).pptx", "A (1).pptx" })]
	[InlineData(new[] { "A", "A", "A (1)", "A (1)" },
		new[] { "A.pptx", "A (2).pptx", "A (1).pptx", "A (1) (1).pptx" })]
	public async Task PreviewAsync_SameOutputName_NumbersLaterOnes(string[] sheets, string[] expected)
	{
		SetupRecipe([.. sheets.Select(sheet => MappingOf(TempPath("data.xlsx"), sheet, TempPath("a.pptx")))]);

		var planned = await _planner.PreviewAsync(RequestFor(), TestContext.Current.CancellationToken);

		planned.Select(job => Path.GetFileName(job.OutputPath)).Should().Equal(expected);
		planned.Should().OnlyContain(job => !job.IsBlocked && job.ConflictKind == ConflictKind.None);
	}

	/// <summary>A numbered name skips the files already on disk, while the first output still replaces its own file.</summary>
	[Fact]
	public async Task PreviewAsync_NumberedFileExists_TakesTheNextFreeNumber()
	{
		Directory.CreateDirectory(TempPath("data"));
		foreach (var name in new[] { "A.pptx", "A (1).pptx", "A (2).pptx" })
			File.WriteAllBytes(TempPath("data", name), []);
		SetupRecipe([
			.. Enumerable.Repeat(MappingOf(TempPath("data.xlsx"), "A", TempPath("a.pptx")), 3)
		]);

		var planned = await _planner.PreviewAsync(RequestFor(), TestContext.Current.CancellationToken);

		planned.Select(job => Path.GetFileName(job.OutputPath)).Should()
			.Equal("A.pptx", "A (3).pptx", "A (4).pptx");
		planned.Select(job => job.ConflictKind).Should()
			.Equal(ConflictKind.OverwritesExistingFile, ConflictKind.None, ConflictKind.None);
	}

	/// <summary>Workbooks of the same name in different folders share an output folder, so their sheets are numbered.</summary>
	[Fact]
	public async Task StartAsync_SameWorkbookNameInTwoFolders_JobsWriteThePreviewedPaths()
	{
		Directory.CreateDirectory(TempPath("other"));
		File.WriteAllBytes(TempPath("other", "data.xlsx"), []);
		SetupRecipe(MappingOf(TempPath("data.xlsx"), "Sheet1", TempPath("a.pptx")),
			MappingOf(TempPath("other", "data.xlsx"), "Sheet1", TempPath("a.pptx")));
		var ct = TestContext.Current.CancellationToken;

		var planned = await _planner.PreviewAsync(RequestFor(), ct);
		await _planner.StartAsync(RequestFor(), ct);

		planned.Select(job => job.OutputPath).Should()
			.Equal(TempPath("data", "Sheet1.pptx"), TempPath("data", "Sheet1 (1).pptx"));
		_runtime.All.OfType<GenerationWorkflow>().Single().Slides.Select(job => job.Output.OutputPath).Should()
			.Equal(planned.Select(job => job.OutputPath));
	}

	/// <summary>An output that is a template or a fallback image of any job in the request blocks the request.</summary>
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task StartAsync_OutputIsAnInputOfTheRequest_IsBlocked(bool asTemplate)
	{
		Directory.CreateDirectory(TempPath("data"));
		File.WriteAllBytes(TempPath("data", "Sheet1.pptx"), []);
		var writer = MappingOf(TempPath("data.xlsx"), "Sheet1", TempPath("template.pptx"));
		var reader = MappingOf(TempPath("data.xlsx"), "Sheet2",
			asTemplate ? TempPath("data", "Sheet1.pptx") : TempPath("template.pptx"));
		if (!asTemplate)
			reader = reader with
			{
				Images = [new ImageInstruction(new HashSet<ShapeIdentifier>(), [], new ImageEditInstruction([]), TempPath("data", "Sheet1.pptx"))]
			};
		SetupRecipe(writer, reader);

		var result = await _planner.StartAsync(RequestFor(), TestContext.Current.CancellationToken);

		result.Should().BeOfType<StartResult.Blocked>().Which.Jobs.Select(job => job.Problem).Should()
			.Equal(JobProblem.OverwritesInput, JobProblem.None);
		_runtime.All.Should().BeEmpty();
	}

	/// <summary>A missing workbook is reported as a problem.</summary>
	[Fact]
	public async Task PreviewAsync_MissingWorkbook_ReportsWorkbookNotFound()
	{
		SetupRecipe(MappingOf(TempPath("missing.xlsx"), "Sheet1", TempPath("template.pptx")));

		var planned = await _planner.PreviewAsync(RequestFor(), TestContext.Current.CancellationToken);

		planned.Should().ContainSingle().Which.Problem.Should().Be(JobProblem.WorkbookNotFound);
	}

	/// <summary>A missing template is reported as a problem.</summary>
	[Fact]
	public async Task PreviewAsync_MissingTemplate_ReportsTemplateNotFound()
	{
		SetupRecipe(MappingOf(TempPath("data.xlsx"), "Sheet1", TempPath("missing.pptx")));

		var planned = await _planner.PreviewAsync(RequestFor(), TestContext.Current.CancellationToken);

		planned.Should().ContainSingle().Which.Problem.Should().Be(JobProblem.TemplateNotFound);
	}

	/// <summary>A template slide index below 1 is reported as a problem.</summary>
	[Fact]
	public async Task PreviewAsync_TemplateSlideIndexZero_ReportsInvalidTemplateSlide()
	{
		SetupRecipe(MappingOf(TempPath("data.xlsx"), "Sheet1", TempPath("template.pptx"), 0));

		var planned = await _planner.PreviewAsync(RequestFor(), TestContext.Current.CancellationToken);

		planned.Should().ContainSingle().Which.Problem.Should().Be(JobProblem.InvalidTemplateSlide);
	}

	/// <summary>A row filter that selects nothing by construction is reported as a problem.</summary>
	[Theory]
	[MemberData(nameof(InvalidRowFilters))]
	public async Task PreviewAsync_InvalidRowFilter_ReportsInvalidRowFilter(RowFilter filter)
	{
		SetupRecipe(MappingOf(TempPath("data.xlsx"), "Sheet1", TempPath("template.pptx"), 1, filter));

		var planned = await _planner.PreviewAsync(RequestFor(), TestContext.Current.CancellationToken);

		planned.Should().ContainSingle().Which.Problem.Should().Be(JobProblem.InvalidRowFilter);
	}

	/// <summary>An output that could hold macros is blocked, as the generated presentations never do.</summary>
	[Theory]
	[InlineData(PresentationType.Pptm)]
	[InlineData(PresentationType.Potm)]
	public async Task StartAsync_MacroEnabledOutput_IsBlocked(PresentationType type)
	{
		SetupRecipe(MappingOf(TempPath("data.xlsx"), "Sheet1", TempPath("template.pptx")));

		var result = await _planner.StartAsync(RequestFor() with { OutputType = type },
			TestContext.Current.CancellationToken);

		result.Should().BeOfType<StartResult.Blocked>().Which.Jobs.Should().ContainSingle()
			.Which.Problem.Should().Be(JobProblem.UnsupportedOutputType);
	}

	/// <summary>An existing output file is a warning that does not block, and the request still starts.</summary>
	[Fact]
	public async Task StartAsync_OutputFileAlreadyExists_WarnsButStarts()
	{
		SetupRecipe(MappingOf(TempPath("data.xlsx"), "Sheet1", TempPath("template.pptx")));
		var outputPath = (await _planner.PreviewAsync(RequestFor(), TestContext.Current.CancellationToken))[0]
			.OutputPath;
		Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
		File.WriteAllBytes(outputPath, []);

		var planned = await _planner.PreviewAsync(RequestFor(), TestContext.Current.CancellationToken);
		var result = await _planner.StartAsync(RequestFor(), TestContext.Current.CancellationToken);

		planned.Should().ContainSingle().Which.ConflictKind.Should().Be(ConflictKind.OverwritesExistingFile);
		result.Should().BeOfType<StartResult.Started>();
	}

	/// <summary>A request with a problem is blocked: nothing is started and nothing throws.</summary>
	[Fact]
	public async Task StartAsync_JobWithMissingWorkbook_ReturnsBlockedAndStartsNothing()
	{
		SetupRecipe(MappingOf(TempPath("missing.xlsx"), "Sheet1", TempPath("template.pptx")));

		var result = await _planner.StartAsync(RequestFor(), TestContext.Current.CancellationToken);

		result.Should().BeOfType<StartResult.Blocked>().Which.Jobs.Should().ContainSingle()
			.Which.Problem.Should().Be(JobProblem.WorkbookNotFound);
		_runtime.All.Should().BeEmpty();
	}

	/// <summary>A started request starts one workflow with one job per output.</summary>
	[Fact]
	public async Task StartAsync_TwoSources_StartsOneWorkflowWithTwoJobs()
	{
		var template = new PresentationSource(new PresentationIdentifier(TempPath("template.pptx")),
			new SlideIdentifier(1));
		SetupRecipe(new Mapping(
		[
			new WorksheetSource(new WorkbookIdentifier(TempPath("data.xlsx")), new WorksheetIdentifier("A")),
			new WorksheetSource(new WorkbookIdentifier(TempPath("data.xlsx")), new WorksheetIdentifier("B"))
		], template, [], []));

		var result = await _planner.StartAsync(RequestFor(), TestContext.Current.CancellationToken);

		var started = result.Should().BeOfType<StartResult.Started>().Subject;
		var workflow = _runtime.Find(started.WorkflowId).Should().BeOfType<GenerationWorkflow>().Subject;
		workflow.Slides.Should().HaveCount(2);
	}

	/// <summary>A second request for an output that a running workflow still owns is blocked, not thrown.</summary>
	[Fact]
	public async Task StartAsync_PathClaimedByActiveWorkflow_ReturnsBlockedWithConflict()
	{
		SetupRecipe(MappingOf(TempPath("data.xlsx"), "Sheet1", TempPath("template.pptx")));
		var ct = TestContext.Current.CancellationToken;
		(await _planner.StartAsync(RequestFor(), ct)).Should().BeOfType<StartResult.Started>();

		var second = await _planner.StartAsync(RequestFor(), ct);

		second.Should().BeOfType<StartResult.Blocked>().Which.Jobs.Should().ContainSingle()
			.Which.ConflictKind.Should().Be(ConflictKind.ConflictsWithActiveRequest);
		_runtime.All.Should().ContainSingle();
	}

	/// <summary>A failed job still owns its output, because it can be resumed, until it is stopped.</summary>
	[Fact]
	public async Task StartAsync_PathOfFailedJob_IsBlockedUntilThatJobIsStopped()
	{
		SetupRecipe(MappingOf(TempPath("data.xlsx"), "Sheet1", TempPath("template.pptx")));
		var ct = TestContext.Current.CancellationToken;
		_sourceInUse = true;
		await _planner.StartAsync(RequestFor(), ct);
		var first = _runtime.All.Single();
		await first.WaitIdleAsync();
		first.Status.Should().Be(WorkflowStatus.Failed);

		(await _planner.StartAsync(RequestFor(), ct)).Should().BeOfType<StartResult.Blocked>();

		await first.StopJobAsync(0);
		(await _planner.StartAsync(RequestFor(), ct)).Should().BeOfType<StartResult.Started>();
	}

	/// <summary>Two concurrent requests for the same output: exactly one starts.</summary>
	[Fact]
	public async Task StartAsync_TwoConcurrentRequestsSameOutput_OnlyOneStarts()
	{
		SetupRecipe(MappingOf(TempPath("data.xlsx"), "Sheet1", TempPath("template.pptx")));
		var ct = TestContext.Current.CancellationToken;

		var results = await Task.WhenAll(_planner.StartAsync(RequestFor(), ct), _planner.StartAsync(RequestFor(), ct));

		results.OfType<StartResult.Started>().Should().ContainSingle();
		results.OfType<StartResult.Blocked>().Should().ContainSingle();
	}
}