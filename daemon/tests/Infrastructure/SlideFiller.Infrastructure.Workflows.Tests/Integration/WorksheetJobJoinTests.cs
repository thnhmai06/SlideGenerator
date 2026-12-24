/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows.Tests
 * File: WorksheetJobJoinTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using NetVips;
using SlideFiller.Application.Documents.Ports;
using SlideFiller.Application.Generation.Messages;
using SlideFiller.Application.Generation.Services;
using SlideFiller.Application.Storage.Ports;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Domain.Images.Cropping;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Shared;
using Xunit;
using static SlideFiller.Infrastructure.Workflows.Tests.Integration.JobFiles;

namespace SlideFiller.Infrastructure.Workflows.Tests.Integration;

/// <summary>A job with pictures: what it keeps in its working folder and how the join goes on.</summary>
[Trait("Category", "Integration")]
public sealed class WorksheetJobJoinTests : IAsyncLifetime
{
	private const int Count = 6;

	private readonly JobFiles _files = new();

	private readonly List<string> _pictures = [];

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	/// <summary>One picture for each record, in the proportions of the frame, so that its bytes are taken as they are.</summary>
	public async ValueTask InitializeAsync()
	{
		await using var harness = new WorkflowTestHarness();
		using var template = await harness.OpenPresentationReadOnlyAsync(_files.Template, Ct);
		var frame = template.Slides.First().Shapes.First(shape => shape.Name == "Picture 7").Bounds;
		const int height = 120;
		var width = (int)Math.Round(height * frame.Width / frame.Height);
		for (var number = 1; number <= Count + 2; number++)
		{
			var path = Path.Combine(_files.Root, $"rec-{number}.png");
			using var black = Image.Black(width, height);
			using var grey = black + number * 20;
			using var picture = grey.Cast(Enums.BandFormat.Uchar);
			picture.WriteToFile(path);
			_pictures.Add(path);
		}

		Records(Count);
	}

	/// <inheritdoc />
	public ValueTask DisposeAsync()
	{
		_files.Dispose();
		return default;
	}

	#region Working folder

	/// <summary>Until the slides are done there is nothing beside the result, and the pictures are files of their own.</summary>
	[Fact]
	public async Task Pause_WhileMakingSlides_KeepsEverythingInTheWorkingFolder()
	{
		await using var harness = Harness();
		var job = await PauseAfterAsync(harness, 3);

		Beside().Should().BeEmpty();
		var folder = Folder(harness);
		File.Exists(Path.Combine(folder, "result.pptx")).Should().BeTrue();
		Directory.GetFiles(folder, "*.png").Should().HaveCount(3);

		await ResumeAsync(harness, job);

		ShouldHaveResult(harness, job, Names(1, Count));
		Directory.Exists(RunFolder(harness)).Should().BeFalse();
	}

	/// <summary>Worksheets have a folder each, also when their names give the same folder, and equal pictures are one file.</summary>
	[Fact]
	public async Task Run_TwoWorksheetsWithEqualPictures_HaveAFolderEach()
	{
		_files.Records(Enumerable.Repeat(_pictures[0], Count));
		await using var harness = Harness();
		var name = new string('a', 70);
		var first = Path.Combine(_files.Root, "out", name + "1.pptx");
		var second = Path.Combine(_files.Root, "out", name + "2.pptx");
		var folders = new HashSet<string>();
		harness.Events.On = @event =>
		{
			if (@event is RowProgressed { Status: RowStatus.Done, Slide: Count })
				lock (folders)
				{
					folders.UnionWith(Directory.GetDirectories(Path.Combine(RunFolder(harness), "book")));
				}
		};

		var workflow = await harness.StartAsync([Plan(first), Plan(second)]);
		await harness.IdleAsync();

		workflow.Status.Should().Be(Status.Complete, harness.ReadLog(workflow.Name));
		folders.Should().HaveCount(2);
		foreach (var output in (string[])[first, second])
		{
			PicturesOf(output).Should().HaveCount(Count)
				.And.AllSatisfy(bytes => bytes.Should().Equal(Pixels(File.ReadAllBytes(_pictures[0]))));
			using var document = PresentationDocument.Open(output, false);
			document.PresentationPart!.SlideParts.SelectMany(slide => slide.ImageParts).Distinct()
				.Where(part =>
				{
					using var stream = part.GetStream(FileMode.Open, FileAccess.Read);
					var content = new MemoryStream();
					stream.CopyTo(content);
					return Pixels(content.ToArray()).SequenceEqual(Pixels(File.ReadAllBytes(_pictures[0])));
				}).Should().ContainSingle("equal pictures are stored once");
		}
	}

	/// <summary>A failed job keeps its folder; stopping it removes the folder.</summary>
	[Fact]
	public async Task Stop_FailedWhileJoining_RemovesThePartialAndTheFolders()
	{
		await using var harness = Harness();
		harness.Joiner.AfterChunk = _ => throw new CrashException();
		var workflow = await harness.StartAsync([Plan()]);
		await harness.IdleAsync();
		workflow.Status.Should().Be(Status.Failed);
		File.Exists(_files.Partial).Should().BeTrue();
		Directory.Exists(Folder(harness)).Should().BeTrue();

		harness.Runtime.Stop([workflow.Name]).Should().Equal(Outcome.Accepted);
		await harness.IdleAsync();

		Beside().Should().BeEmpty();
		Directory.Exists(RunFolder(harness)).Should().BeFalse();
	}

	/// <summary>Deleting a paused run removes the partial file and the folders.</summary>
	[Fact]
	public async Task Delete_PausedWhileJoining_RemovesThePartialAndTheFolders()
	{
		await using var harness = Harness();
		harness.PauseAtChunk(2);
		var workflow = await harness.StartAsync([Plan()]);
		await harness.IdleAsync();

		await harness.Runtime.DeleteAsync([workflow.Name]);
		await harness.IdleAsync();

		Beside().Should().BeEmpty();
		Directory.Exists(RunFolder(harness)).Should().BeFalse();
	}

	/// <summary>A new run begins with empty folders, whatever an unreadable run of its name left.</summary>
	[Fact]
	public async Task Start_LeftoverFolders_AreEmptied()
	{
		await using var harness = Harness();
		var workspace = harness.Service<IWorkspace>();
		string[] left = [Path.Combine(workspace.CacheRoot, "test", "old"), Path.Combine(workspace.WorkingRoot, "test", "old")];
		foreach (var folder in left) Directory.CreateDirectory(folder);
		var found = true;
		harness.Events.On = @event =>
		{
			if (@event is RowProgressed) found = left.Any(Directory.Exists);
		};

		await harness.StartAsync([Plan()]);
		await harness.IdleAsync();

		found.Should().BeFalse();
	}

	#endregion

	#region Pause and crash around the join

	/// <summary>A pause keeps what was appended, and the next run only adds the rest.</summary>
	/// <param name="chunk">The chunk the pause comes after.</param>
	[Theory]
	[InlineData(1)]
	[InlineData(Count)]
	public async Task Pause_WhileJoining_GoesOnWithoutMakingASlide(int chunk)
	{
		OldResult();
		await using var harness = Harness();
		harness.PauseAtChunk(chunk);
		var workflow = await harness.StartAsync([Plan()]);
		await harness.IdleAsync();
		var job = workflow.Worksheets[0];
		job.Status.Should().Be(Status.Paused);
		File.ReadAllText(_files.Output).Should().Be("old result");
		Directory.GetFiles(Folder(harness), "*.png").Should().HaveCount(Count - chunk);
		var made = Made(harness);

		await ResumeAsync(harness, job);

		ShouldHaveResult(harness, job, Names(1, Count));
		Made(harness).Should().Be(made);
		harness.ReadLog(workflow.Name).Should().NotContain("starts over");
	}

	/// <summary>A process that dies in the join goes on from the last durable chunk.</summary>
	/// <param name="durable">Whether the chunks before the death were durable.</param>
	/// <param name="chunk">The chunk the death comes after; 0 for before the first one.</param>
	[Theory]
	[InlineData(false, 0)]
	[InlineData(false, 1)]
	[InlineData(false, 4)]
	[InlineData(true, 4)]
	[InlineData(true, Count)]
	public async Task Resume_CrashedWhileJoining_FinishesTheJoin(bool durable, int chunk)
	{
		OldResult();
		var (first, id) = await CrashAsync(harness =>
		{
			harness.Joiner.SavesEveryChunk = durable;
			if (chunk == 0) harness.Events.On = @event =>
			{
				// Told last before the join is opened.
				if (@event is RowProgressed { Status: RowStatus.Done, Slide: Count }) throw new CrashException();
			};
			else harness.Joiner.AfterChunk = appended =>
			{
				if (appended == chunk) throw new CrashException();
			};
		});
		await using var _ = first;

		var (second, job) = await ResumeCrashedAsync(first, id);
		await using var __ = second;

		ShouldHaveResult(second, job, Names(1, Count));
		second.ReadLog(id).Should().NotContain("starts over");
	}

	/// <summary>A crash after the move leaves the working folder, and nothing is made again.</summary>
	[Fact]
	public async Task Resume_CrashedAfterTheFinalMove_RemovesTheFolderAndKeepsTheResult()
	{
		OldResult();
		var (first, id) = await CrashAsync(harness => { }, FaultyFiles.Into(files => files.Moved = (source, _) =>
		{
			if (source == _files.Partial) throw new CrashException();
		}));
		await using var _ = first;
		var result = await File.ReadAllBytesAsync(_files.Output, Ct);
		File.Exists(Path.Combine(Folder(first), "result.pptx")).Should().BeTrue();

		var (second, job) = await ResumeCrashedAsync(first, id);
		await using var __ = second;

		job.Status.Should().Be(Status.Complete);
		(await File.ReadAllBytesAsync(_files.Output, Ct)).Should().Equal(result);
		Made(second).Should().Be(0);
		second.ReadLog(id).Should().NotContain("starts over");
		Directory.Exists(RunFolder(second)).Should().BeFalse();
	}

	#endregion

	#region Starting over

	/// <summary>When pictures have moved into a file that is gone or changed, everything is made again.</summary>
	/// <param name="delete">Whether the partial file is deleted rather than cut.</param>
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task Resume_PartialGoneOrChanged_StartsOver(bool delete)
	{
		await using var harness = Harness();
		var job = await PauseAtChunkAsync(harness, 3);
		if (delete) File.Delete(_files.Partial);
		else
			await using (var file = new FileStream(_files.Partial, FileMode.Open))
			{
				file.SetLength(file.Length - 100);
			}

		await ResumeAsync(harness, job);

		ShouldHaveResult(harness, job, Names(1, Count));
		Made(harness).Should().Be(2 * Count);
		harness.ReadLog(job.Workflow.Name).Should().Contain("starts over");
	}

	/// <summary>A picture file a power cut left empty or wrong is not put into the result.</summary>
	/// <param name="content">What is in the file instead.</param>
	[Theory]
	[InlineData("")]
	[InlineData("wrong")]
	public async Task Resume_BadPictureFile_StartsOverInTheSameRun(string content)
	{
		await using var harness = Harness();
		var job = await PauseAfterAsync(harness, Count - 1);
		await File.WriteAllTextAsync(Directory.GetFiles(Folder(harness), "*.png")[0], content, Ct);

		await ResumeAsync(harness, job);

		ShouldHaveResult(harness, job, Names(1, Count));
		harness.ReadLog(job.Workflow.Name).Should().Contain("starts over");
	}

	/// <summary>A picture of a kept slide that is missing makes everything again.</summary>
	[Fact]
	public async Task Resume_PictureOfAKeptSlideMissing_StartsOver()
	{
		await using var harness = Harness();
		var job = await PauseAfterAsync(harness, 3);
		File.Delete(Directory.GetFiles(Folder(harness), "*.png")[0]);

		await ResumeAsync(harness, job);

		ShouldHaveResult(harness, job, Names(1, Count));
		harness.ReadLog(job.Workflow.Name).Should().Contain("starts over");
	}

	/// <summary>Rows added once joining has begun only add their slides: the old ones and their pictures stay.</summary>
	[Fact]
	public async Task Resume_MoreRowsAfterJoiningBegan_GoesOnWithTheNewRows()
	{
		await using var harness = Harness();
		var job = await PauseAtChunkAsync(harness, 3);
		Records(Count + 2);
		var opened = harness.Joiner.Opened;

		await ResumeAsync(harness, job);

		ShouldHaveResult(harness, job, Names(1, Count + 2));
		Made(harness).Should().Be(Count + 2);
		harness.Joiner.Opened.Should().Be(opened + 1);
		harness.ReadLog(job.Workflow.Name).Should().NotContain("starts over");
	}

	/// <summary>Fewer rows keep the slides, and the join is finished.</summary>
	[Fact]
	public async Task Resume_FewerRowsAfterJoiningBegan_FinishesTheJoin()
	{
		await using var harness = Harness();
		var job = await PauseAtChunkAsync(harness, 3);
		Records(2);

		await ResumeAsync(harness, job);

		ShouldHaveResult(harness, job, Names(1, Count));
		Made(harness).Should().Be(Count);
	}

	/// <summary>A join that never opens is an error after one new start.</summary>
	[Fact]
	public async Task Run_JoinNeverOpens_FailsAfterOneNewStart()
	{
		var joiner = new NeverJoiner();
		await using var harness = Harness(services => services.AddSingleton<IPictureJoiner>(joiner));

		var workflow = await harness.StartAsync([Plan()]);
		await harness.IdleAsync();

		workflow.Worksheets[0].Error.Should().BeOfType<UnexpectedProblem>();
		joiner.Opened.Should().Be(2);
	}

	#endregion

	#region What stops a job

	/// <summary>A partial file held by another program fails the job before any work.</summary>
	[Fact]
	public async Task Resume_PartialHeld_FailsLocked()
	{
		await using var harness = Harness();
		var job = await PauseAtChunkAsync(harness, 3);

		await using (new FileStream(_files.Partial, FileMode.Open, FileAccess.Read, FileShare.None))
		{
			await ResumeAsync(harness, job);
		}

		job.Error.Should().Be(new PresentationProblem.Locked(_files.Partial));
		await ResumeAsync(harness, job);
		ShouldHaveResult(harness, job, Names(1, Count));
		Made(harness).Should().Be(Count);
	}

	/// <summary>A full disk while a picture is written fails the job, and a resume goes on.</summary>
	[Fact]
	public async Task Run_DiskFullWhileMaking_FailsAndCanGoOn()
	{
		var full = true;
		var pictures = 0;
		await using var harness = Harness(FaultyFiles.Into(files => files.Creating = path =>
		{
			if (full && path.EndsWith(".png.tmp") && ++pictures == 4) throw DiskFull();
		}));
		var workflow = await harness.StartAsync([Plan()]);
		await harness.IdleAsync();
		var job = workflow.Worksheets[0];

		job.Error.Should().Be(new DiskFullProblem(Folder(harness)));
		job.Warnings.Should().Be(0);

		full = false;
		await ResumeAsync(harness, job);

		ShouldHaveResult(harness, job, Names(1, Count));
		harness.ReadLog(job.Workflow.Name).Should().NotContain("starts over");
	}

	/// <summary>A full disk while a pause saves the slides is told, and a resume goes on.</summary>
	[Fact]
	public async Task Pause_DiskFullWhileSaving_FailsAndCanGoOn()
	{
		var full = false;
		await using var harness = Harness(FaultyFiles.Into(files => files.Moving = (from, _) =>
		{
			if (full && from.EndsWith(".saving.pptx")) throw DiskFull();
		}));
		harness.Events.SavesAfter = _ => false;
		harness.PauseAfter(3);
		var pause = harness.Events.On!;
		harness.Events.On = @event =>
		{
			pause(@event);
			full = @event is RowProgressed { Status: RowStatus.Done, Slide: 3 };
		};
		var workflow = await harness.StartAsync([Plan()]);
		await harness.IdleAsync();
		var job = workflow.Worksheets[0];

		job.Status.Should().Be(Status.Failed);
		job.Error.Should().BeOfType<DiskFullProblem>();
		Made(harness).Should().Be(3);

		full = false;
		await ResumeAsync(harness, job);

		ShouldHaveResult(harness, job, Names(1, Count));
	}

	/// <summary>A full disk while joining fails the job, keeps what is durable, and a resume goes on.</summary>
	[Fact]
	public async Task Run_DiskFullWhileJoining_FailsAndCanGoOn()
	{
		await using var harness = Harness();
		harness.Joiner.AfterChunk = chunk =>
		{
			if (chunk == 3) throw DiskFull();
		};
		var workflow = await harness.StartAsync([Plan()]);
		await harness.IdleAsync();
		var job = workflow.Worksheets[0];

		job.Error.Should().Be(new DiskFullProblem(_files.Partial));

		harness.Joiner.AfterChunk = null;
		await ResumeAsync(harness, job);

		ShouldHaveResult(harness, job, Names(1, Count));
		Made(harness).Should().Be(Count);
	}

	#endregion

	#region Helpers

	private static IOException DiskFull()
	{
		return new IOException("No space left.", OperatingSystem.IsWindows() ? unchecked((int)0x80070070) : 28);
	}

	private void Records(int count)
	{
		_files.Records(_pictures.Take(count));
	}

	private PresentationPlan Plan(string? output = null)
	{
		return _files.Plan(output, [
			new ImageInstruction(new HashSet<ShapeIdentifier> { new("Picture 7") },
				[new ColumnIdentifier("Provider")],
				new ImageEditInstruction([new AnchorOption { Type = AnchorType.Image }]))
		]);
	}

	private void OldResult()
	{
		Directory.CreateDirectory(Path.GetDirectoryName(_files.Output)!);
		File.WriteAllText(_files.Output, "old result");
	}

	private string[] Beside()
	{
		var folder = Path.GetDirectoryName(_files.Output)!;
		return Directory.Exists(folder)
			? [.. Directory.GetFiles(folder).Where(file => file != _files.Output)]
			: [];
	}

	private static string RunFolder(WorkflowTestHarness harness)
	{
		return Path.Combine(harness.TempRoot, "working", "test");
	}

	private static string Folder(WorkflowTestHarness harness)
	{
		return Path.Combine(RunFolder(harness), "book", "result");
	}

	// Slides made by this daemon, each counted as often as it was made.
	private static int Made(WorkflowTestHarness harness)
	{
		return harness.Events.All.OfType<RowProgressed>().Count(row => row.Status == RowStatus.Done);
	}

	private static WorkflowTestHarness Harness(Action<IServiceCollection>? configure = null)
	{
		var harness = new WorkflowTestHarness(configure);
		harness.Events.Paced = false;
		return harness;
	}

	private async Task<WorksheetJob> PauseAfterAsync(WorkflowTestHarness harness, int slide)
	{
		harness.PauseAfter(slide);
		return await PausedAsync(harness);
	}

	private async Task<WorksheetJob> PauseAtChunkAsync(WorkflowTestHarness harness, int chunk)
	{
		harness.PauseAtChunk(chunk);
		return await PausedAsync(harness);
	}

	private async Task<WorksheetJob> PausedAsync(WorkflowTestHarness harness)
	{
		var workflow = await harness.StartAsync([Plan()]);
		await harness.IdleAsync();
		workflow.Status.Should().Be(Status.Paused);
		return workflow.Worksheets[0];
	}

	private static async Task ResumeAsync(WorkflowTestHarness harness, WorksheetJob job)
	{
		harness.Runtime.Resume([job.Workflow.Name]).Should().Equal(Outcome.Accepted);
		await harness.IdleAsync();
	}

	private async Task<(WorkflowTestHarness Harness, string Name)> CrashAsync(Action<WorkflowTestHarness> fault,
		Action<IServiceCollection>? configure = null)
	{
		var harness = Harness(configure);
		fault(harness);
		var workflow = await harness.StartAsync([Plan()]);
		await harness.IdleAsync();
		workflow.Status.Should().Be(Status.Failed);
		await harness.Runtime.ShutdownAsync();
		return (harness, workflow.Name);
	}

	private static async Task<(WorkflowTestHarness Harness, WorksheetJob Job)> ResumeCrashedAsync(
		WorkflowTestHarness crashed, string id)
	{
		var harness = WorkflowTestHarness.OpenRecoveredOn(crashed);
		harness.Events.Paced = false;
		await harness.Runtime.RecoverAsync(Ct);
		var job = ((GenerationRun)harness.Find(id)!).Worksheets[0];
		await ResumeAsync(harness, job);
		return (harness, job);
	}

	// The pixels of the picture of each slide, in slide order.
	private static List<byte[]> PicturesOf(string path)
	{
		using var document = PresentationDocument.Open(path, false);
		new OpenXmlValidator(DocumentFormat.OpenXml.FileFormatVersions.Microsoft365).Validate(document, Ct)
			.Select(error => error.Description).Should().BeEmpty();
		var presentation = document.PresentationPart!;
		return presentation.Presentation!.SlideIdList!.Elements<DocumentFormat.OpenXml.Presentation.SlideId>()
			.Select(id => (SlidePart)presentation.GetPartById(id.RelationshipId!))
			.Select(slide =>
			{
				var shape = slide.Slide!.Descendants<DocumentFormat.OpenXml.Presentation.NonVisualDrawingProperties>()
					.Single(properties => properties.Name == "Picture 7").Parent!.Parent!;
				var id = shape.Descendants<DocumentFormat.OpenXml.Drawing.Blip>().Single().Embed!.Value!;
				using var stream = slide.GetPartById(id).GetStream(FileMode.Open, FileAccess.Read);
				var content = new MemoryStream();
				stream.CopyTo(content);
				return Pixels(content.ToArray());
			})
			.ToList();
	}

	private static byte[] Pixels(byte[] picture)
	{
		using var image = NetVips.Image.NewFromBuffer(picture);
		return image.WriteToMemory<byte>();
	}

	private void ShouldHaveResult(WorkflowTestHarness harness, WorksheetJob job, IEnumerable<string> records)
	{
		job.Status.Should().Be(Status.Complete, harness.ReadLog(job.Workflow.Name));
		var pictures = PicturesOf(_files.Output);
		var expected = records.Select(name => Pixels(File.ReadAllBytes(Path.Combine(_files.Root, name + ".png")))).ToList();
		pictures.Should().HaveCount(expected.Count);
		for (var i = 0; i < expected.Count; i++) pictures[i].Should().Equal(expected[i], $"of slide {i + 1}");
		Beside().Should().BeEmpty();
	}

	private sealed class NeverJoiner : IPictureJoiner
	{
		public int Opened { get; private set; }

		public IPictureJoin? Open(PictureJoinPaths paths)
		{
			Opened++;
			return null;
		}

		public bool TakeBack(PictureJoinPaths paths)
		{
			return false;
		}
	}

	#endregion
}
