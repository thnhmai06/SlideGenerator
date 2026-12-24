/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows.Tests
 * File: WorksheetTotalTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideFiller.Application.Generation.Services;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Domain.Workflows.Control;
using Xunit;

namespace SlideFiller.Infrastructure.Workflows.Tests.Integration;

/// <summary>The rows a worksheet has to make, shown before it starts.</summary>
public sealed class WorksheetTotalTests : IAsyncDisposable
{
	private readonly CompileFiles _files = new();
	private readonly WorkflowTestHarness _harness = new();

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	/// <summary>Releases the harness and the files.</summary>
	public async ValueTask DisposeAsync()
	{
		await _harness.DisposeAsync();
		_files.Dispose();
	}

	/// <summary>A new run tells the rows of every worksheet, also of one that is waiting for a place.</summary>
	[Fact]
	public async Task Run_WaitingWorksheet_HasItsTotal()
	{
		var run = await PausedAfterOneSlideAsync();

		_harness.Events.All.OfType<WorkflowAdded>().Single().Workflow.Jobs.Select(job => job.Total).Should()
			.Equal(3, 5);
		Totals(_harness, run).Should().Equal(3, 5);
	}

	/// <summary>A worksheet paused before its first start keeps its total after a restart of the daemon.</summary>
	[Fact]
	public async Task Recover_WorksheetNeverStarted_HasItsTotal()
	{
		var run = await PausedAfterOneSlideAsync();
		await _harness.Runtime.ShutdownAsync();

		await using var restarted = WorkflowTestHarness.OpenRecoveredOn(_harness);
		await restarted.Runtime.RecoverAsync(Ct);

		Totals(restarted, run).Should().Equal(3, 5);
	}

	/// <summary>The rows the worksheet reads itself win over those counted when the run was made.</summary>
	[Fact]
	public async Task Resume_WorkbookChangedBeforeTheStart_ShowsTheRowsRead()
	{
		var run = await PausedAfterOneSlideAsync();
		_files.Workbook("book.xlsx", ("A", 3), ("B", 7));

		_harness.Runtime.Resume([run]);
		await _harness.IdleAsync();

		Totals(_harness, run).Should().Equal(3, 7);
	}

	private async Task<string> PausedAfterOneSlideAsync()
	{
		_harness.Settings.MaxConcurrentWorksheets = 1;
		var book = _files.Workbook("book.xlsx", ("A", 3), ("B", 5));
		var request = _files.Request(_files.Map(CompileFiles.Source(book, "A"), CompileFiles.Source(book, "B")));
		_harness.PauseAfter(1);
		var run = (await _harness.Service<IGenerator>().RunAsync(request)).Require();
		await _harness.IdleAsync();
		_harness.Runtime.List().Single().Jobs.Should().OnlyContain(job => job.Status == Status.Paused);
		return run;
	}

	private static IEnumerable<int?> Totals(WorkflowTestHarness harness, string run)
	{
		return harness.Runtime.List().Single(listed => listed.Name == run).Jobs.Select(job => job.Total);
	}
}
