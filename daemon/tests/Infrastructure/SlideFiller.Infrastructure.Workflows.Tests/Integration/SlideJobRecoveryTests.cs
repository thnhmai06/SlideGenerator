/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows.Tests
 * File: SlideJobRecoveryTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Net;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using SlideFiller.Application.Cloud.Ports;
using SlideFiller.Application.Generation.Services;
using SlideFiller.Application.Workflows.Services;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Cloud;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Domain.Generation.Pictures;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Domain.Images.Cropping;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Workflows;
using Xunit;
using static SlideFiller.Infrastructure.Workflows.Tests.Integration.JobFiles;

namespace SlideFiller.Infrastructure.Workflows.Tests.Integration;

/// <summary>Where a job goes on after a crash, a pause or a change, checked by which record is on which slide.</summary>
[Trait("Category", "Integration")]
public sealed class SlideJobRecoveryTests : IDisposable
{
	private readonly JobFiles _files = new();

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	/// <inheritdoc />
	public void Dispose()
	{
		_files.Dispose();
	}

	#region A crash at each step

	/// <summary>A crash before anything was saved makes the file from the first slide.</summary>
	[Fact]
	public async Task Resume_CrashedBeforeTheFirstSave_MakesEverySlide()
	{
		var (first, id) = await CrashAsync(Moving(source => source.EndsWith(".saving.pptx"), 1), 4);
		await using var _ = first;
		StateOf(first, id).Saved.Should().Be(0);

		var (second, job) = await ResumeAsync(first, id);
		await using var __ = second;

		await ShouldHaveResult(second, job, Names(1, 12));
	}

	/// <summary>A file saved just before the crash holds more than the state: what is past it is made again.</summary>
	[Fact]
	public async Task Resume_CrashedBetweenFileAndState_DropsAndRemakesTheUnrecordedSlides()
	{
		var (first, id) = await CrashAsync(Moved(source => source.EndsWith(".saving.pptx"), 2), 4);
		await using var _ = first;
		StateOf(first, id).Saved.Should().Be(4);
		(await RecordsOn(first, _files.Partial)).Should().Equal(Names(1, 8));
		_files.Records([.. Names(1, 5), "new-6", .. Names(7, 12)]);

		var (second, job) = await ResumeAsync(first, id);
		await using var __ = second;

		await ShouldHaveResult(second, job, [.. Names(1, 5), "new-6", .. Names(7, 12)]);
	}

	/// <summary>A crash inside a save keeps the last whole working file.</summary>
	[Fact]
	public async Task Resume_CrashedInsideASave_GoesOnFromTheLastWholeFile()
	{
		var (first, id) = await CrashAsync(Moving(source => source.EndsWith(".saving.pptx"), 2), 4);
		await using var _ = first;
		StateOf(first, id).Saved.Should().Be(4);
		(await RecordsOn(first, _files.Partial)).Should().Equal(Names(1, 4));

		var (second, job) = await ResumeAsync(first, id);
		await using var __ = second;

		await ShouldHaveResult(second, job, Names(1, 12));
	}

	/// <summary>A crash before the final move only leaves the move to do.</summary>
	[Fact]
	public async Task Resume_CrashedBeforeTheFinalMove_OnlyMoves()
	{
		OldResult();
		var (first, id) = await CrashAsync(Moving(IsFinal, 1), 4);
		await using var _ = first;
		File.ReadAllText(_files.Output).Should().Be("old result");
		_files.Records(["new-1", .. Names(2, 12)]);

		var (second, job) = await ResumeAsync(first, id);
		await using var __ = second;

		await ShouldHaveResult(second, job, Names(1, 12));
	}

	/// <summary>A crash after the final move leaves nothing to do, whether there was an older result or not.</summary>
	/// <param name="older">Whether an older result was replaced.</param>
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task Resume_CrashedAfterTheFinalMove_KeepsTheResult(bool older)
	{
		if (older) OldResult();
		var (first, id) = await CrashAsync(Moved(IsFinal, 1), 4);
		await using var _ = first;
		var result = await File.ReadAllBytesAsync(_files.Output, Ct);
		_files.Records(["new-1", .. Names(2, 12)]);

		var (second, job) = await ResumeAsync(first, id);
		await using var __ = second;

		job.Status.Should().Be(Status.Complete);
		(await File.ReadAllBytesAsync(_files.Output, Ct)).Should().Equal(result);
		File.Exists(_files.Partial).Should().BeFalse();
		second.ReadLog(id).Should().NotContain("starts over");
	}

	/// <summary>An older result is not taken for the one the job was about to move.</summary>
	[Fact]
	public async Task Resume_WorkingFileGoneBeforeTheMove_StartsOverInsteadOfKeepingTheOlderResult()
	{
		OldResult();
		var (first, id) = await CrashAsync(Moving(IsFinal, 1), 4);
		await using var _ = first;
		File.Delete(_files.Partial);

		var (second, job) = await ResumeAsync(first, id);
		await using var __ = second;

		await ShouldHaveResult(second, job, Names(1, 12));
		second.ReadLog(id).Should().Contain("starts over");
	}

	#endregion

	#region Where a job goes on

	/// <summary>A working file left by something else does not count.</summary>
	[Fact]
	public async Task Start_LeftoverWorkingFile_MakesANewOne()
	{
		Directory.CreateDirectory(Path.GetDirectoryName(_files.Partial)!);
		File.Copy(_files.Template, _files.Partial);
		await using var harness = Harness();

		var workflow = await harness.StartAsync([_files.Plan()]);
		await harness.IdleAsync();

		await ShouldHaveResult(harness, workflow.Slides[0], Names(1, 12));
	}

	/// <summary>A pause saves what is finished, and the job goes on at the next position with the source as it is now.</summary>
	/// <param name="now">How many records there are when it goes on.</param>
	/// <param name="slides">How many slides the result has.</param>
	[Theory]
	[InlineData(12, 12)]
	[InlineData(20, 20)]
	[InlineData(7, 7)]
	[InlineData(5, 5)]
	[InlineData(3, 5)]
	[InlineData(0, 5)]
	public async Task Resume_SourceChangedWhilePaused_GoesOnFromTheSavedPosition(int now, int slides)
	{
		await using var harness = Harness();
		var job = await PauseAtAsync(harness, 5);
		job.State.Saved.Should().Be(5);
		(await RecordsOn(harness, _files.Partial)).Should().Equal(Names(1, 5));
		_files.Records([.. Names(1, now).Select((name, index) => index == 2 ? "new-3" : name)]);

		await ResumeAsync(harness, job);

		await ShouldHaveResult(harness, job, Names(1, slides));
		job.State.Total.Should().Be(slides);
		if (now != 12) harness.ReadLog(job.Workflow.Id).Should().Contain($"12 records before, {now} now");
	}

	/// <summary>A pause in the middle of a slide drops that slide and keeps the finished ones and their warnings.</summary>
	[Fact]
	public async Task Pause_InTheMiddleOfASlide_DropsItAndMakesItAgain()
	{
		var slow = true;
		var cloud = Substitute.For<ICloudClient>();
		cloud.InspectAsync(Arg.Any<Uri>(), Arg.Any<HttpClient?>(), Arg.Any<CancellationToken>())
			.Returns(async call =>
			{
				if (slow && call.ArgAt<Uri>(0).AbsoluteUri.EndsWith("rec-4"))
					await Task.Delay(Timeout.Infinite, call.ArgAt<CancellationToken>(2));
				return await Task.FromException<ContentInformation>(
					new HttpRequestException("gone", null, HttpStatusCode.NotFound));
			});
		var clients = Substitute.For<IHttpClientFactory>();
		clients.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient());
		_files.Records(Names(1, 12).Select(name => $"http://example.com/{name}"));
		await using var harness = Harness(services =>
		{
			services.AddSingleton(cloud);
			services.AddSingleton(clients);
		});
		var job = await PauseAtAsync(harness, 4, images: Pictures("Provider"));

		job.State.Saved.Should().Be(3);
		job.Warnings.Should().Be(3);
		(await RecordsOn(harness, _files.Partial)).Should().Equal(Names(1, 3));

		slow = false;
		await ResumeAsync(harness, job);

		await ShouldHaveResult(harness, job, Names(1, 12));
		job.Warnings.Should().Be(12);
	}

	/// <summary>A row added at the top moves the records, so one of them is made twice.</summary>
	[Fact]
	public async Task Resume_RowInsertedAtTheTop_MakesARecordTwice()
	{
		await using var harness = Harness();
		var job = await PauseAtAsync(harness, 5);
		_files.Records(["new-0", .. Names(1, 12)]);

		await ResumeAsync(harness, job);

		await ShouldHaveResult(harness, job, [.. Names(1, 5), .. Names(5, 12)]);
	}

	/// <summary>A working file with fewer slides than the state is filled from where it ends.</summary>
	[Fact]
	public async Task Resume_WorkingFileShorterThanTheState_GoesOnWhereItEnds()
	{
		await using var harness = Harness();
		var job = await PauseAtAsync(harness, 9);
		await RemoveSlidesAsync(harness, 5);
		_files.Records([.. Names(1, 4), "new-5", "new-6", .. Names(7, 12)]);

		await ResumeAsync(harness, job);

		await ShouldHaveResult(harness, job, [.. Names(1, 5), "new-6", .. Names(7, 12)]);
	}

	/// <summary>Without a working file that can be read the job starts over and says so.</summary>
	/// <param name="garbage">Whether the file is there but broken.</param>
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task Resume_NoReadableWorkingFile_StartsOver(bool garbage)
	{
		await using var harness = Harness();
		var job = await PauseAtAsync(harness, 9);
		if (garbage) await File.WriteAllTextAsync(_files.Partial, "not a presentation", Ct);
		else File.Delete(_files.Partial);
		_files.Records(["new-1", .. Names(2, 12)]);

		await ResumeAsync(harness, job);

		await ShouldHaveResult(harness, job, ["new-1", .. Names(2, 12)]);
		harness.ReadLog(job.Workflow.Id).Should().Contain("starts over");
	}

	/// <summary>A change of the template shows on the slides made after it.</summary>
	[Fact]
	public async Task Resume_TemplateEdited_NewSlidesFollowIt()
	{
		await using var harness = Harness();
		var job = await PauseAtAsync(harness, 5);
		_files.EditTemplate("{{Provider}}", "{{Provider}} edited");

		await ResumeAsync(harness, job);

		await ShouldHaveResult(harness, job, Names(1, 12));
		var texts = await harness.TextsOfAsync(_files.Output, Ct);
		texts.Select(text => text.Contains(" edited")).Should()
			.Equal(Enumerable.Range(1, 12).Select(slide => slide > 5));
	}

	#endregion

	#region What stops a job, and what it keeps

	/// <summary>A source that cannot be read fails the job, keeps the slides and lets it go on after a repair.</summary>
	/// <param name="what">Which file or part is broken.</param>
	/// <param name="problem">The problem the job fails with.</param>
	[Theory]
	[InlineData("workbook", typeof(WorkbookProblem.NotFound))]
	[InlineData("worksheet", typeof(WorksheetProblem.NotFound))]
	[InlineData("template", typeof(TemplateProblem.NotFound))]
	[InlineData("layout", typeof(TemplateProblem.Changed))]
	public async Task Resume_SourceBroken_FailsKeepsTheSlidesAndGoesOnAfterARepair(string what, Type problem)
	{
		OldResult();
		await using var harness = Harness();
		var job = await PauseAtAsync(harness, 5);
		var broken = what is "workbook" or "worksheet" ? _files.Workbook : _files.Template;
		var good = await File.ReadAllBytesAsync(broken, Ct);
		if (what == "worksheet") _files.Records(Names(1, 12), "Other");
		else if (what == "layout") _files.EditTemplate("slideLayout", "otherLayout");
		else File.Delete(broken);

		await ResumeAsync(harness, job);

		job.Status.Should().Be(Status.Failed);
		job.Error.Should().BeOfType(problem);
		job.State.Saved.Should().Be(5);
		(await RecordsOn(harness, _files.Partial)).Should().Equal(Names(1, 5));
		File.ReadAllText(_files.Output).Should().Be("old result");

		await File.WriteAllBytesAsync(broken, good, Ct);
		await ResumeAsync(harness, job);

		await ShouldHaveResult(harness, job, Names(1, 12));
	}

	/// <summary>A worksheet that lost every record before the first slide writes no file.</summary>
	[Fact]
	public async Task Start_NoRecord_CompletesWithoutAFile()
	{
		OldResult();
		_files.Records(0);
		await using var harness = Harness();

		var workflow = await harness.StartAsync([_files.Plan()]);
		await harness.IdleAsync();

		workflow.Status.Should().Be(Status.Complete);
		File.ReadAllText(_files.Output).Should().Be("old result");
		File.Exists(_files.Partial).Should().BeFalse();
		harness.ReadLog(workflow.Id).Should().Contain("nothing to make");
	}

	/// <summary>Stopping drops the working file and leaves the older result alone.</summary>
	[Fact]
	public async Task Stop_Paused_DropsTheWorkingFileAndKeepsTheOlderResult()
	{
		OldResult();
		await using var harness = Harness();
		var job = await PauseAtAsync(harness, 5);

		harness.Runtime.Stop([job.Workflow.Id]);
		await harness.IdleAsync();

		File.Exists(_files.Partial).Should().BeFalse();
		File.ReadAllText(_files.Output).Should().Be("old result");
	}

	/// <summary>An older result held by another program fails the job before it does any work.</summary>
	[Fact]
	public async Task Start_OlderResultHeld_FailsLockedAndCanGoOn()
	{
		OldResult();
		await using var harness = Harness();
		GenerationWorkflow workflow;
		await using (new FileStream(_files.Output, FileMode.Open, FileAccess.Read, FileShare.None))
		{
			workflow = await harness.StartAsync([_files.Plan()]);
			await harness.IdleAsync();
		}

		workflow.Slides[0].Error.Should().BeOfType<OutputProblem.Locked>();
		File.ReadAllText(_files.Output).Should().Be("old result");
		await ResumeAsync(harness, workflow.Slides[0]);
		await ShouldHaveResult(harness, workflow.Slides[0], Names(1, 12));
	}

	/// <summary>A move the other program refuses keeps everything for the next time.</summary>
	[Fact]
	public async Task Run_MoveRefused_FailsLockedThenOnlyMoves()
	{
		OldResult();
		var refuse = true;
		await using var harness = Harness(FaultyFiles.Into(files => files.Moving = (_, destination) =>
		{
			if (IsFinalTarget(destination) && refuse) throw new IOException("in use");
		}));
		var workflow = await harness.StartAsync([_files.Plan()]);
		await harness.IdleAsync();
		var job = workflow.Slides[0];
		job.Error.Should().BeOfType<OutputProblem.Locked>();
		File.ReadAllText(_files.Output).Should().Be("old result");

		refuse = false;
		_files.Records(["new-1", .. Names(2, 12)]);
		await ResumeAsync(harness, job);

		await ShouldHaveResult(harness, job, Names(1, 12));
	}

	#endregion

	#region Warnings and log

	/// <summary>Slides made again after a crash do not count their warnings twice.</summary>
	[Fact]
	public async Task Resume_CrashedWithUnrecordedWarnings_CountsEachSlideOnce()
	{
		var (first, id) = await CrashAsync(Moved(source => source.EndsWith(".saving.pptx"), 2), 4, Pictures("Provider"));
		await using var _ = first;

		var (second, job) = await ResumeAsync(first, id);
		await using var __ = second;

		job.Status.Should().Be(Status.Complete);
		job.Warnings.Should().Be(12);
	}

	/// <summary>A column that works after one that does not is no warning.</summary>
	[Fact]
	public async Task Run_SecondColumnWorks_PlacesItsPictureWithoutAWarning()
	{
		var photo = Path.GetFullPath(Path.Combine("fixtures", "faces", "single", "f_0.jpg"));
		if (!File.Exists(photo)) Assert.Skip("faces fixtures not downloaded");
		_files.Records(Names(1, 2).Select(name => Path.Combine(_files.Root, name + ".png")), other: photo);
		await using var harness = Harness();

		var workflow = await harness.StartAsync([_files.Plan(images: Pictures("Provider", "Other"))]);
		await harness.IdleAsync();

		workflow.Slides[0].Warnings.Should().Be(0);
		harness.ReadLog(workflow.Id).Should().Contain("Placed the picture of column 'Other'");
	}

	/// <summary>The log tells no cell text, and the workbook once however many of its files fail with it.</summary>
	[Fact]
	public async Task Run_Log_HasNoCellTextAndOneLinePerWorkbookProblem()
	{
		await using var harness = Harness();
		var workflow = await harness.StartAsync([_files.Plan()]);
		await harness.IdleAsync();
		harness.ReadLog(workflow.Id).Should().NotContain("rec-").And.Contain("12 records");

		File.Delete(_files.Workbook);
		var workbook = Guid.CreateVersion7();
		var failing = await harness.StartAsync([
			_files.Plan(Path.Combine(_files.Root, "a.pptx")) with { WorkbookId = workbook },
			_files.Plan(Path.Combine(_files.Root, "b.pptx")) with { WorkbookId = workbook }
		]);
		await harness.IdleAsync();

		harness.ReadLog(failing.Id).Split('\n').Count(line => line.Contains("\"level\":\"Error\"")).Should().Be(1);
	}

	#endregion

	#region Helpers

	private static ImageInstruction[] Pictures(params string[] columns)
	{
		return
		[
			new ImageInstruction(new HashSet<ShapeIdentifier> { new("Picture 7") },
				[.. columns.Select(column => new ColumnIdentifier(column))],
				new ImageEditInstruction([new AnchorOption { Type = AnchorType.Image }]))
		];
	}

	private WorkflowTestHarness Harness(Action<IServiceCollection>? faults = null)
	{
		var harness = new WorkflowTestHarness(faults);
		harness.Events.Paced = false;
		return harness;
	}

	private void OldResult()
	{
		Directory.CreateDirectory(Path.GetDirectoryName(_files.Output)!);
		File.WriteAllText(_files.Output, "old result");
	}

	private bool IsFinalTarget(string destination)
	{
		return destination == _files.Output;
	}

	private static bool IsFinal(string source)
	{
		return source.EndsWith(".partial.pptx");
	}

	private static Action<FaultyFiles> Moving(Func<string, bool> which, int time)
	{
		var count = 0;
		return files => files.Moving = (source, _) =>
		{
			if (which(source) && ++count == time) throw new CrashException();
		};
	}

	private static Action<FaultyFiles> Moved(Func<string, bool> which, int time)
	{
		var count = 0;
		return files => files.Moved = (source, _) =>
		{
			if (which(source) && ++count == time) throw new CrashException();
		};
	}

	// Runs a job saving every few slides until the fault hits.
	private async Task<(WorkflowTestHarness Harness, WorkflowId Id)> CrashAsync(Action<FaultyFiles> fault, int every,
		IReadOnlyList<ImageInstruction>? images = null)
	{
		var harness = Harness(FaultyFiles.Into(fault));
		harness.Events.SavesAfter = slide => slide % every == 0;
		var workflow = await harness.StartAsync([_files.Plan(images: images)]);
		await harness.IdleAsync();
		workflow.Status.Should().Be(Status.Failed);
		await harness.Runtime.ShutdownAsync();
		return (harness, workflow.Id);
	}

	private static SlideJobState StateOf(WorkflowTestHarness harness, WorkflowId id)
	{
		var stored = harness.Store.LoadAllAsync().GetAwaiter().GetResult();
		return harness.Codec.Read<SlideJobState>(stored.Single(run => run.Workflow.Id == id).Jobs.Single().State);
	}

	// A new daemon on the same database.
	private async Task<(WorkflowTestHarness Harness, SlideJob Job)> ResumeAsync(WorkflowTestHarness crashed,
		WorkflowId id)
	{
		var harness = WorkflowTestHarness.OpenRecoveredOn(crashed);
		harness.Events.Paced = false;
		await harness.Runtime.RecoverAsync(Ct);
		var job = ((GenerationWorkflow)harness.Find(id)!).Slides[0];
		await ResumeAsync(harness, job);
		return (harness, job);
	}

	private static async Task ResumeAsync(WorkflowTestHarness harness, SlideJob job)
	{
		harness.Runtime.Resume([job.Workflow.Id]).Should().Equal(Outcome.Accepted);
		await harness.IdleAsync();
	}

	// Pauses while slide number "slide" is being made, which is then the last one finished.
	private async Task<SlideJob> PauseAtAsync(WorkflowTestHarness harness, int slide,
		IReadOnlyList<ImageInstruction>? images = null)
	{
		harness.Events.SavesAfter = _ => false;
		harness.Events.On = @event =>
		{
			if (@event is not Application.Generation.Messages.SlideProgressed
			    { Status: SlideStatus.Processing } started || started.Slide != slide) return;
			harness.Events.On = null;
			harness.Runtime.Pause([started.Id]);
		};
		var workflow = await harness.StartAsync([_files.Plan(images: images)]);
		await harness.IdleAsync();
		workflow.Status.Should().Be(Status.Paused);
		return workflow.Slides[0];
	}

	private async Task RemoveSlidesAsync(WorkflowTestHarness harness, int keep)
	{
		var presentation = await harness.OpenForEditAsync(_files.Partial);
		using (presentation)
		{
			while (presentation.SlideCount > keep) presentation.RemoveSlideAt(presentation.SlideCount - 1);
			presentation.Save();
		}
	}

	private async Task ShouldHaveResult(WorkflowTestHarness harness, SlideJob job, IEnumerable<string> records)
	{
		job.Status.Should().Be(Status.Complete, harness.ReadLog(job.Workflow.Id));
		(await RecordsOn(harness, _files.Output)).Should().Equal(records);
		Directory.GetFiles(Path.GetDirectoryName(_files.Output)!).Should().Equal(_files.Output);
	}

	#endregion
}
