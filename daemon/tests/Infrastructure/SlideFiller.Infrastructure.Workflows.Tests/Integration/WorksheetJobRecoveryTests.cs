/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows.Tests
 * File: WorksheetJobRecoveryTests.cs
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
using SlideFiller.Application.Generation.Messages;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Generation.Services;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Cloud;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Domain.Images.Cropping;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Workflows;
using SlideFiller.Infrastructure.Documents.Services;
using Xunit;
using static SlideFiller.Infrastructure.Workflows.Tests.Integration.JobFiles;

namespace SlideFiller.Infrastructure.Workflows.Tests.Integration;

/// <summary>Where a job goes on after a crash, a pause or a change, checked by which record is on which slide.</summary>
[Trait("Category", "Integration")]
public sealed class WorksheetJobRecoveryTests : IDisposable
{
	private readonly JobFiles _files = new();

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	/// <inheritdoc />
	public void Dispose()
	{
		_files.Dispose();
	}

	#region A crash at each step

	/// <summary>A failure before the first save keeps the older result, and every slide is made.</summary>
	[Fact]
	public async Task Resume_FailedBeforeTheFirstSave_KeepsTheOlderResultThenMakesEverySlide()
	{
		OldResult();
		await using var harness = Harness();
		harness.Events.SavesAfter = _ => false;
		harness.Events.On = @event =>
		{
			if (@event is RowProgressed { Status: RowStatus.Done, Slide: 3 }) throw new CrashException();
		};
		var workflow = await harness.StartAsync([_files.Plan()]);
		await harness.IdleAsync();
		workflow.Status.Should().Be(Status.Failed);
		File.ReadAllText(_files.Output).Should().Be("old result");
		harness.Events.On = null;

		await ResumeAsync(harness, workflow.Worksheets[0]);

		await ShouldHaveResult(harness, workflow.Worksheets[0], Names(1, 12));
	}

	/// <summary>A first save that never came leaves no file, and nothing of it counts.</summary>
	[Fact]
	public async Task Resume_CrashedInTheFirstSave_MakesEverySlide()
	{
		var (first, id) = await CrashAsync(saves => saves.Before = _ => throw new CrashException(), 4);
		await using var _ = first;
		StateOf(first, id).Saved.Should().Be(0);
		File.Exists(_files.Output).Should().BeFalse();

		var (second, job) = await ResumeAsync(first, id);
		await using var __ = second;

		await ShouldHaveResult(second, job, Names(1, 12));
	}

	/// <summary>The slides in the file count, also those the state was never told of.</summary>
	/// <param name="save">The save after which the process dies.</param>
	[Theory]
	[InlineData(1)]
	[InlineData(2)]
	public async Task Resume_CrashedBetweenFileAndState_GoesOnAfterTheSlidesInTheFile(int save)
	{
		var (first, id) = await CrashAsync(After(save), 4);
		await using var _ = first;
		StateOf(first, id).Saved.Should().Be(4 * (save - 1));
		(await RecordsOn(first, _files.Output)).Should().Equal(Names(1, 4 * save));
		_files.Records(Enumerable.Range(1, 12).Select(n => $"new-{n}"));

		var (second, job) = await ResumeAsync(first, id);
		await using var __ = second;

		await ShouldHaveResult(second, job,
			[.. Names(1, 4 * save), .. Enumerable.Range((4 * save) + 1, 12 - (4 * save)).Select(n => $"new-{n}")]);
		second.ReadLog(id).Should().NotContain("starts over");
	}

	/// <summary>A process that dies in the last save, or right after it, leaves the rest or nothing to do.</summary>
	[Fact]
	public async Task Resume_CrashedAfterTheLastSave_KeepsTheFile()
	{
		var (first, id) = await CrashAsync(After(3), 4);
		await using var _ = first;
		var result = await File.ReadAllBytesAsync(_files.Output, Ct);

		var (second, job) = await ResumeAsync(first, id);
		await using var __ = second;

		job.Status.Should().Be(Status.Complete);
		(await File.ReadAllBytesAsync(_files.Output, Ct)).Should().Equal(result);
		job.State.Saved.Should().Be(12);
	}

	/// <summary>A save that was cut off is undone as the daemon starts, or when the job is stopped before that.</summary>
	/// <param name="restarts">Whether a new daemon starts; otherwise the job is stopped.</param>
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task Recover_SaveCutOff_IsUndone(bool restarts)
	{
		await using var harness = Harness();
		var job = await PauseAtAsync(harness, 5);
		var saved = await File.ReadAllBytesAsync(_files.Output, Ct);
		var folder = Path.Combine(harness.TempRoot, "working", "test", "book", "result");
		Directory.CreateDirectory(folder);
		await using (var file = File.Open(_files.Output, FileMode.Open))
		{
			new SaveUndo(Path.Combine(folder, "save.undo")).Write(file, file.Length - 500);
			file.SetLength(file.Length - 500);
			file.Seek(0, SeekOrigin.End);
			file.Write(new byte[300]);
		}

		if (restarts)
		{
			await harness.Runtime.ShutdownAsync();
			await using var second = WorkflowTestHarness.OpenRecoveredOn(harness);
			await second.Runtime.RecoverAsync(Ct);
		}
		else
		{
			harness.Runtime.Stop([job.Workflow.Name]);
			await harness.IdleAsync();
		}

		(await File.ReadAllBytesAsync(_files.Output, Ct)).Should().Equal(saved);
	}

	#endregion

	#region Where a job goes on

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
		(await RecordsOn(harness, _files.Output)).Should().Equal(Names(1, 5));
		_files.Records([.. Names(1, now).Select((name, index) => index == 2 ? "new-3" : name)]);

		await ResumeAsync(harness, job);

		await ShouldHaveResult(harness, job, Names(1, slides));
		job.State.Total.Should().Be(slides);
		if (now != 12) harness.ReadLog(job.Workflow.Name).Should().Contain($"12 rows before, {now} now");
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
		(await RecordsOn(harness, _files.Output)).Should().Equal(Names(1, 3));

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

	/// <summary>Slides the user removed from the file are made again from where it ends.</summary>
	[Fact]
	public async Task Resume_SlidesRemovedByTheUser_GoesOnWhereTheFileEnds()
	{
		await using var harness = Harness();
		var job = await PauseAtAsync(harness, 9);
		await EditAsync(harness, presentation =>
		{
			while (presentation.SlideCount > 5) presentation.RemoveSlideAt(presentation.SlideCount - 1);
		});
		_files.Records([.. Names(1, 4), "new-5", "new-6", .. Names(7, 12)]);

		await ResumeAsync(harness, job);

		await ShouldHaveResult(harness, job, [.. Names(1, 5), "new-6", .. Names(7, 12)]);
	}

	/// <summary>A slide the user added counts like any other.</summary>
	[Fact]
	public async Task Resume_SlideAddedByTheUser_GoesOnAfterIt()
	{
		await using var harness = Harness();
		var job = await PauseAtAsync(harness, 5);
		using (var template = await harness.OpenPresentationReadOnlyAsync(_files.Template, Ct))
		{
			await EditAsync(harness, presentation => presentation.AddSlide(template.Slides.First()));
		}

		await ResumeAsync(harness, job);

		await ShouldHaveResult(harness, job, [.. Names(1, 5), "", .. Names(7, 12)]);
	}

	/// <summary>Without its file the job starts over and says so.</summary>
	[Fact]
	public async Task Resume_FileDeleted_StartsOver()
	{
		await using var harness = Harness();
		var job = await PauseAtAsync(harness, 9);
		File.Delete(_files.Output);
		_files.Records(["new-1", .. Names(2, 12)]);

		await ResumeAsync(harness, job);

		await ShouldHaveResult(harness, job, ["new-1", .. Names(2, 12)]);
		harness.ReadLog(job.Workflow.Name).Should().Contain("starts over");
	}

	/// <summary>A file that cannot be read is told and left alone, whoever wrote it.</summary>
	[Fact]
	public async Task Resume_FileUnreadable_FailsAndLeavesIt()
	{
		await using var harness = Harness();
		var job = await PauseAtAsync(harness, 9);
		await File.WriteAllTextAsync(_files.Output, "not a presentation", Ct);

		await ResumeAsync(harness, job);

		job.Error.Should().Be(new TemplateProblem.Corrupt(_files.Output));
		File.ReadAllText(_files.Output).Should().Be("not a presentation");
		File.Delete(_files.Output);
		await ResumeAsync(harness, job);
		await ShouldHaveResult(harness, job, Names(1, 12));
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
		(await RecordsOn(harness, _files.Output)).Should().Equal(Names(1, 5));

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
		harness.ReadLog(workflow.Name).Should().Contain("nothing to make");
	}

	/// <summary>Stopping or deleting keeps the slides that are saved.</summary>
	/// <param name="deletes">Whether the run is deleted.</param>
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task Stop_Paused_KeepsTheSlides(bool deletes)
	{
		OldResult();
		await using var harness = Harness();
		var job = await PauseAtAsync(harness, 5);

		if (deletes) await harness.Runtime.DeleteAsync([job.Workflow.Name]);
		else harness.Runtime.Stop([job.Workflow.Name]);
		await harness.IdleAsync();

		(await RecordsOn(harness, _files.Output)).Should().Equal(Names(1, 5));
		Directory.Exists(Path.Combine(harness.TempRoot, "working", "test")).Should().BeFalse();
		if (!deletes) job.State.Should().BeEquivalentTo(new { Saved = 5, Total = 12 });
	}

	/// <summary>Stopping before a slide is finished leaves the older result.</summary>
	[Fact]
	public async Task Stop_NoSlideFinished_KeepsTheOlderResult()
	{
		OldResult();
		await using var harness = Harness();
		harness.Events.On = @event =>
		{
			if (@event is WorkflowLogWritten { Line.Content: WorksheetRead } read) harness.Runtime.Stop([read.Workflow]);
		};

		var workflow = await harness.StartAsync([_files.Plan()]);
		await harness.IdleAsync();

		workflow.Status.Should().Be(Status.Cancelled);
		File.ReadAllText(_files.Output).Should().Be("old result");
	}

	/// <summary>An older result held by another program fails the job before it does any work.</summary>
	[Fact]
	public async Task Start_OlderResultHeld_FailsLockedAndCanGoOn()
	{
		OldResult();
		await using var harness = Harness();
		GenerationRun workflow;
		await using (new FileStream(_files.Output, FileMode.Open, FileAccess.Read, FileShare.None))
		{
			workflow = await harness.StartAsync([_files.Plan()]);
			await harness.IdleAsync();
		}

		workflow.Worksheets[0].Error.Should().BeOfType<PresentationProblem.Locked>();
		File.ReadAllText(_files.Output).Should().Be("old result");
		await ResumeAsync(harness, workflow.Worksheets[0]);
		await ShouldHaveResult(harness, workflow.Worksheets[0], Names(1, 12));
	}

	/// <summary>A file the user has open in another program fails the job until it is closed.</summary>
	[Fact]
	public async Task Resume_FileHeld_FailsLockedAndCanGoOn()
	{
		await using var harness = Harness();
		var job = await PauseAtAsync(harness, 5);
		await using (new FileStream(_files.Output, FileMode.Open, FileAccess.Read, FileShare.None))
		{
			await ResumeAsync(harness, job);
		}

		job.Error.Should().Be(new PresentationProblem.Locked(_files.Output));
		await ResumeAsync(harness, job);
		await ShouldHaveResult(harness, job, Names(1, 12));
	}

	/// <summary>A folder that cannot be made is told, at the start as well as at the first save.</summary>
	/// <param name="atOnce">Whether it is so from the start.</param>
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task Run_FolderCannotBeMade_FailsNotWritableAndCanGoOn(bool atOnce)
	{
		var folder = Path.GetDirectoryName(_files.Output)!;
		// A file is in the way of the folder.
		if (atOnce) await File.WriteAllTextAsync(folder, "", Ct);
		await using var harness = Harness();
		harness.Events.SavesAfter = row => row == 4;
		harness.Events.On = @event =>
		{
			if (@event is RowProgressed { Status: RowStatus.Done, Slide: 3 }) File.WriteAllText(folder, "");
		};

		var workflow = await harness.StartAsync([_files.Plan()]);
		await harness.IdleAsync();

		workflow.Worksheets[0].Error.Should().Be(new PresentationProblem.FolderNotWritable(folder));
		harness.Events.All.OfType<RowProgressed>().Any().Should().Be(!atOnce);
		harness.Events.On = null;
		File.Delete(folder);
		await ResumeAsync(harness, workflow.Worksheets[0]);
		await ShouldHaveResult(harness, workflow.Worksheets[0], Names(1, 12));
	}

	/// <summary>A run that is stopped while the drive with a half saved file is away puts that file right later.</summary>
	[Fact]
	public async Task Stop_FolderAwayWithSaveCutOff_IsUndoneAtTheNextStart()
	{
		var folder = Path.GetDirectoryName(_files.Output)!;
		await using var harness = Harness();
		harness.PauseAfter(3);
		var workflow = await harness.StartAsync([_files.Plan()]);
		await harness.IdleAsync();
		var before = await File.ReadAllBytesAsync(_files.Output, Ct);
		const int cut = 1000;
		byte[] record = [.. BitConverter.GetBytes((long)cut), .. BitConverter.GetBytes((long)before.Length - cut), .. before[cut..]];
		var working = Path.Combine(harness.TempRoot, "working", "test", "book", "result");
		Directory.CreateDirectory(working);
		await File.WriteAllBytesAsync(Path.Combine(working, "save.undo"),
			[.. record, .. System.Security.Cryptography.SHA256.HashData(record)], Ct);
		await File.WriteAllBytesAsync(_files.Output, before[..cut], Ct);
		Directory.Move(folder, folder + "-away");

		await ResumeAsync(harness, workflow.Worksheets[0]);
		workflow.Worksheets[0].Error.Should().Be(new PresentationProblem.FolderNotWritable(folder));
		harness.Runtime.Stop([workflow.Name]).Should().Equal(Outcome.Accepted);
		await harness.IdleAsync();
		workflow.Status.Should().Be(Status.Cancelled);
		Directory.Move(folder + "-away", folder);
		await harness.Store.FlushAsync();
		await using var next = WorkflowTestHarness.OpenRecoveredOn(harness);
		await next.Runtime.RecoverAsync(Ct);

		(await File.ReadAllBytesAsync(_files.Output, Ct)).Should().Equal(before);
		Directory.Exists(working).Should().BeFalse();
	}

	/// <summary>A folder that goes away while the job runs is told, and the job goes on when it is back.</summary>
	[Fact]
	public async Task Run_FolderLostBetweenSaves_FailsNotWritableAndCanGoOn()
	{
		if (OperatingSystem.IsWindows()) Assert.Skip("Windows does not move a folder with a held file.");
		var folder = Path.GetDirectoryName(_files.Output)!;
		await using var harness = Harness();
		harness.Events.SavesAfter = slide => slide % 4 == 0;
		harness.Saves.Before = save =>
		{
			if (save == 2) Directory.Move(folder, folder + "-away");
		};
		var workflow = await harness.StartAsync([_files.Plan()]);
		await harness.IdleAsync();
		var job = workflow.Worksheets[0];
		job.Error.Should().Be(new PresentationProblem.FolderNotWritable(folder));

		Directory.Move(folder + "-away", folder);
		(await RecordsOn(harness, _files.Output)).Should().Equal(Names(1, 4));
		await ResumeAsync(harness, job);

		await ShouldHaveResult(harness, job, Names(1, 12));
		harness.ReadLog(job.Workflow.Name).Should().NotContain("starts over");
	}

	#endregion

	#region Warnings and log

	/// <summary>A crash before the state is saved loses no warning and counts none twice.</summary>
	[Fact]
	public async Task Resume_CrashedWithUnrecordedWarnings_CountsEachSlideOnce()
	{
		var (first, id) = await CrashAsync(After(2), 4, Pictures("Provider"));
		await using var _ = first;

		var (second, job) = await ResumeAsync(first, id);
		await using var __ = second;

		job.Status.Should().Be(Status.Complete);
		job.Warnings.Should().Be(12);
	}

	/// <summary>The progress a client sees never goes back while a worksheet is saved.</summary>
	[Fact]
	public async Task Run_WithSaves_TellsAProgressThatOnlyGrows()
	{
		await using var harness = Harness();
		harness.Events.SavesAfter = slide => slide % 4 == 0;

		await harness.StartAsync([_files.Plan()]);
		await harness.IdleAsync();

		harness.Events.All.OfType<JobChanged>().Select(change => change.Job.Current).Should().BeInAscendingOrder();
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

		workflow.Worksheets[0].Warnings.Should().Be(0);
		harness.ReadLog(workflow.Name).Should().Contain("Placed the picture of column 'Other'");
	}

	/// <summary>The log tells no cell text, and the workbook once however many of its files fail with it.</summary>
	[Fact]
	public async Task Run_Log_HasNoCellTextAndOneLinePerWorkbookProblem()
	{
		await using var harness = Harness();
		var workflow = await harness.StartAsync([_files.Plan()]);
		await harness.IdleAsync();
		harness.ReadLog(workflow.Name).Should().NotContain("rec-").And.Contain("12 rows");

		File.Delete(_files.Workbook);
		var failing = await harness.StartAsync([
			_files.Plan(Path.Combine(_files.Root, "a.pptx")),
			_files.Plan(Path.Combine(_files.Root, "b.pptx"))
		]);
		await harness.IdleAsync();

		harness.ReadLog(failing.Name).Split('\n').Count(line => line.Contains("\"level\":\"Error\"")).Should().Be(1);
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

	private static Action<WorkflowTestHarness.SteppedStore> After(int save)
	{
		return saves => saves.After = number =>
		{
			if (number == save) throw new CrashException();
		};
	}

	// Runs a job saving every few slides until the fault hits.
	private async Task<(WorkflowTestHarness Harness, string Name)> CrashAsync(
		Action<WorkflowTestHarness.SteppedStore> fault, int every,
		IReadOnlyList<ImageInstruction>? images = null)
	{
		var harness = Harness();
		fault(harness.Saves);
		harness.Events.SavesAfter = slide => slide % every == 0;
		var workflow = await harness.StartAsync([_files.Plan(images: images)]);
		await harness.IdleAsync();
		workflow.Status.Should().Be(Status.Failed);
		await harness.Runtime.ShutdownAsync();
		return (harness, workflow.Name);
	}

	private static WorksheetState StateOf(WorkflowTestHarness harness, string id)
	{
		var stored = harness.Store.LoadAllAsync().GetAwaiter().GetResult();
		return harness.Codec.Read<WorksheetState>(stored.Single(run => run.Workflow.Name == id).Jobs.Single().State);
	}

	// A new daemon on the same database.
	private async Task<(WorkflowTestHarness Harness, WorksheetJob Job)> ResumeAsync(WorkflowTestHarness crashed,
		string id)
	{
		var harness = WorkflowTestHarness.OpenRecoveredOn(crashed);
		harness.Events.Paced = false;
		await harness.Runtime.RecoverAsync(Ct);
		var job = ((GenerationRun)harness.Find(id)!).Worksheets[0];
		await ResumeAsync(harness, job);
		return (harness, job);
	}

	private static async Task ResumeAsync(WorkflowTestHarness harness, WorksheetJob job)
	{
		harness.Runtime.Resume([job.Workflow.Name]).Should().Equal(Outcome.Accepted);
		await harness.IdleAsync();
	}

	// Pauses while slide number "slide" is being made, which is then the last one finished.
	private async Task<WorksheetJob> PauseAtAsync(WorkflowTestHarness harness, int slide,
		IReadOnlyList<ImageInstruction>? images = null)
	{
		harness.Events.SavesAfter = _ => false;
		harness.Events.On = @event =>
		{
			if (@event is not RowProgressed
			    { Status: RowStatus.Processing } started || started.Row != slide) return;
			harness.Events.On = null;
			harness.Runtime.Pause([started.Run]);
		};
		var workflow = await harness.StartAsync([_files.Plan(images: images)]);
		await harness.IdleAsync();
		workflow.Status.Should().Be(Status.Paused);
		return workflow.Worksheets[0];
	}

	// Edits the file as another program does while the job is paused.
	private async Task EditAsync(WorkflowTestHarness harness, Action<Presentation> edit)
	{
		using var presentation = await harness.OpenForEditAsync(_files.Output);
		edit(presentation);
		presentation.Save();
	}

	private async Task ShouldHaveResult(WorkflowTestHarness harness, WorksheetJob job, IEnumerable<string> records)
	{
		job.Status.Should().Be(Status.Complete, harness.ReadLog(job.Workflow.Name));
		(await RecordsOn(harness, _files.Output)).Should().Equal(records);
		Directory.GetFiles(Path.GetDirectoryName(_files.Output)!).Should().Equal(_files.Output);
	}

	#endregion
}
