/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows.Tests
 * File: WorkflowLogIntegrationTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using Microsoft.Extensions.Logging;
using SlideFiller.Application.Workflows.Services;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Domain.Workflows.Workflows;
using Xunit;

namespace SlideFiller.Infrastructure.Workflows.Tests.Integration;

/// <summary>The log of a workflow through the real runtime: what is written, numbered, announced and read back.</summary>
public sealed class WorkflowLogIntegrationTests
{
	private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(60);

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	/// <summary>
	///     Across a pause and a resume the numbers stay contiguous, the events are exactly the entries of the file,
	///     and a client that asks for the log after a number and merges the events misses and doubles nothing.
	/// </summary>
	[Fact(DisplayName = "INTEGRATION: workflow log numbers survive pause and resume, events equal the file")]
	public async Task Log_AcrossPauseAndResume_IsContiguousAndAnnounced()
	{
		await using var harness = new WorkflowTestHarness();
		var workflow = await harness.StartAsync([harness.BuildSpec()], "log");

		// The job saves every 10 rows, so after the first save it still has rows to do.
		await WorkflowTestHarness.WaitUntilAsync(() => workflow.Slides[0].State.CurrentRow >= 10, TestTimeout,
			"the job saved ten rows", Ct);
		await workflow.PauseAsync();

		var cut = harness.Announced(workflow.Id).Count / 2;
		var fetched = await harness.GetLogsAsync(workflow.Id, cut);
		var streamed = harness.Announced(workflow.Id);

		await workflow.ResumeAsync();
		await WorkflowTestHarness.WaitForStatusAsync(workflow, WorkflowStatus.Complete, TestTimeout, Ct);
		await workflow.WaitIdleAsync().WaitAsync(TestTimeout, Ct);

		var file = await harness.GetLogsAsync(workflow.Id);
		file.Select(e => e.Number).Should().Equal(Enumerable.Range(1, file.Count));
		harness.Announced(workflow.Id).Should().BeEquivalentTo(file, options => options.WithStrictOrdering());

		fetched.Concat(streamed.Where(e => e.Number > cut)).Select(e => e.Number).Distinct()
			.Should().Equal(Enumerable.Range(cut + 1, streamed.Count - cut), "a merge leaves no gap and no double");

		var messages = file.Select(e => e.Message).ToList();
		messages.Should().Contain(m => m.Contains("started")).And.Contain(m => m.Contains("paused"))
			.And.Contain(m => m.Contains("resumed")).And.Contain(m => m.StartsWith("Read ", StringComparison.Ordinal))
			.And.Contain(m => m.Contains("Row 2 done")).And.Contain(m => m.Contains("complete"));
		file.Where(e => e.Message.StartsWith("Row ", StringComparison.Ordinal)).Should()
			.OnlyContain(e => e.Job == 0 && e.Row != null);
	}

	/// <summary>The line that tells why a job failed belongs to that job and carries the exception.</summary>
	[Fact(DisplayName = "INTEGRATION: a job failure entry carries its job and the error")]
	public async Task Log_FailedJob_CarriesItsJob()
	{
		await using var harness = new WorkflowTestHarness();
		var workflow = await harness.StartAsync(
			[harness.BuildSpec(rowRange: new IndexRangeFilter(1, 2)), harness.BuildSpec("NonExistent")], "fails");
		await workflow.WaitIdleAsync().WaitAsync(TestTimeout, Ct);

		var failure = (await harness.GetLogsAsync(workflow.Id)).Single(e => e.Level == LogLevel.Error
		                                                                    && e.Message.Contains("failed",
			                                                                    StringComparison.Ordinal));
		failure.Job.Should().Be(1);
		failure.Row.Should().BeNull();
		failure.Error.Should().Contain("NonExistent");
	}

	/// <summary>Deleting a workflow leaves no log file behind, and nothing writes it again.</summary>
	[Fact(DisplayName = "INTEGRATION: delete does not recreate the log file")]
	public async Task Delete_AfterPause_LeavesNoLogFile()
	{
		await using var harness = new WorkflowTestHarness();
		var workflow = await harness.StartAsync([harness.BuildSpec()], "delete");
		await WorkflowTestHarness.WaitUntilAsync(() => workflow.Slides[0].State.CurrentRow >= 1, TestTimeout,
			"the job saved a row", Ct);
		await workflow.PauseAsync();

		await harness.Runtime.DeleteAsync(workflow.Id);
		await Task.Delay(300, Ct);

		File.Exists(Path.Combine(harness.LogFolder, $"{workflow.Id.Value}.log")).Should().BeFalse();
	}
}