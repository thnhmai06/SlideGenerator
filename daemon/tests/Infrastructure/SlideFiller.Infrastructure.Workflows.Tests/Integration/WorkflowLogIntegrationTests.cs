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
using SlideFiller.Domain.Documents.Workbooks;
using Xunit;
using SlideFiller.Shared;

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
		harness.PauseAfter(10);
		var workflow = await harness.StartAsync([harness.BuildSpec()], "log");

		await harness.IdleAsync();

		harness.Runtime.Resume([workflow.Name]);
		await harness.IdleAsync();

		var file = harness.Announced(workflow.Name);
		file.Select(e => e.Number).Should().Equal(Enumerable.Range(1, file.Count).Select(n => (long)n));
		harness.ReadLog(workflow.Name).Split('\n', StringSplitOptions.RemoveEmptyEntries).Should().HaveCount(file.Count);
		var messages = file.Select(e => e.Message).ToList();
		messages.Should().Contain(m => m.StartsWith("Started", StringComparison.Ordinal)).And.Contain("Paused.")
			.And.Contain("Resumed.").And.Contain(m => m.StartsWith("Read ", StringComparison.Ordinal))
			.And.Contain(m => m.StartsWith("Row done ", StringComparison.Ordinal)).And.Contain(m => m.StartsWith("Saved ", StringComparison.Ordinal));
		file.Where(e => e.Message.StartsWith("Row done ", StringComparison.Ordinal)).Should()
			.OnlyContain(e => e.At.Any(at => at.Key == "worksheet") && e.At.Any(at => at.Key == "row"));
	}

	/// <summary>The line that tells why a job failed belongs to that job and carries the exception.</summary>
	[Fact(DisplayName = "INTEGRATION: a job failure entry carries its job and the error")]
	public async Task Log_FailedJob_CarriesItsJob()
	{
		await using var harness = new WorkflowTestHarness();
		var workflow = await harness.StartAsync(
			[harness.BuildSpec(rowRange: new IndexRangeFilter(1, 2)), harness.BuildSpec("NonExistent")], "fails");
		await harness.IdleAsync();

		var failure = harness.Announced(workflow.Name).Single(e => e.Level == LogLevel.Error);
		failure.At.Should().ContainSingle(at => at.Key == "worksheet")
			.Which.Value.ToString().Should().Be(workflow.Worksheets[1].Output.Name);
		failure.Message.Should().Contain("NonExistent");
	}

	/// <summary>Deleting a workflow leaves no log file behind, and nothing writes it again.</summary>
	[Fact(DisplayName = "INTEGRATION: delete does not recreate the log file")]
	public async Task Delete_AfterPause_LeavesNoLogFile()
	{
		await using var harness = new WorkflowTestHarness();
		harness.PauseAfter(1);
		var workflow = await harness.StartAsync([harness.BuildSpec()], "delete");
		await harness.IdleAsync();

		await harness.Runtime.DeleteAsync([workflow.Name]);
		await harness.IdleAsync();

		File.Exists(Path.Combine(harness.LogFolder, $"{Naming.FolderName(workflow.Name)}.log")).Should().BeFalse();
	}
}