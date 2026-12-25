/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows.Tests
 * File: WorksheetJobSaveTests.cs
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

/// <summary>A job with pictures: how they get from its working folder into the presentation.</summary>
[Trait("Category", "Integration")]
public sealed class WorksheetJobSaveTests : IAsyncLifetime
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
			using var grey = black + (number * 20);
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

	/// <summary>Pictures wait in the working folder until a save, and are in the presentation after it.</summary>
	[Fact]
	public async Task Pause_WhileMakingSlides_PutsTheWaitingPicturesIntoThePresentation()
	{
		await using var harness = Harness();
		harness.Events.SavesAfter = _ => false;
		var waiting = 0;
		harness.Saves.Before = _ => waiting = Directory.GetFiles(Folder(harness), "*.png").Length;
		var job = await PauseAfterAsync(harness, 3);

		waiting.Should().Be(3);
		Directory.GetFiles(Folder(harness)).Should().BeEmpty();
		ShouldShow(Names(1, 3));

		await ResumeAsync(harness, job);

		ShouldHaveResult(harness, job, Names(1, Count));
		Made(harness).Should().Be(Count);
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

	#region Failures

	/// <summary>
	///     A picture file that is not what was written fails the save, which leaves the file as it was; the slides since
	///     then are made again when the user resumes, and never by themselves.
	/// </summary>
	/// <param name="content">What is in the file instead.</param>
	/// <param name="save">The save that finds it.</param>
	[Theory]
	[InlineData("", 1)]
	[InlineData("wrong", 2)]
	public async Task Run_BadPictureFile_FailsOnceAndCanGoOn(string content, int save)
	{
		await using var harness = Harness();
		harness.Events.SavesAfter = slide => slide % 2 == 0;
		harness.Saves.Before = number =>
		{
			if (number == save) File.WriteAllText(Directory.GetFiles(Folder(harness), "*.png")[0], content);
		};
		var workflow = await harness.StartAsync([Plan()]);
		await harness.IdleAsync();
		var job = workflow.Worksheets[0];
		job.Error.Should().BeOfType<UnexpectedProblem>();
		if (save == 1) File.Exists(_files.Output).Should().BeFalse();
		else ShouldShow(Names(1, 2));

		await ResumeAsync(harness, job);

		ShouldHaveResult(harness, job, Names(1, Count));
	}

	#endregion

	#region What stops a job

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
		await using var harness = Harness();
		harness.Saves.Before = _ =>
		{
			if (full) throw DiskFull();
		};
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

	/// <summary>A full disk in a later save fails the job, keeps what was saved, and a resume goes on.</summary>
	[Fact]
	public async Task Run_DiskFullWhileSaving_FailsAndCanGoOn()
	{
		await using var harness = Harness();
		harness.Saves.Before = save =>
		{
			if (save == 4) throw DiskFull();
		};
		var workflow = await harness.StartAsync([Plan()]);
		await harness.IdleAsync();
		var job = workflow.Worksheets[0];

		job.Error.Should().Be(new DiskFullProblem(_files.Output));
		ShouldShow(Names(1, 3));

		await ResumeAsync(harness, job);

		ShouldHaveResult(harness, job, Names(1, Count));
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
		ShouldShow(records);
		Beside().Should().BeEmpty();
	}

	private void ShouldShow(IEnumerable<string> records)
	{
		var pictures = PicturesOf(_files.Output);
		var expected = records.Select(name => Pixels(File.ReadAllBytes(Path.Combine(_files.Root, name + ".png")))).ToList();
		pictures.Should().HaveCount(expected.Count);
		for (var i = 0; i < expected.Count; i++) pictures[i].Should().Equal(expected[i], $"of slide {i + 1}");
	}

	#endregion
}
