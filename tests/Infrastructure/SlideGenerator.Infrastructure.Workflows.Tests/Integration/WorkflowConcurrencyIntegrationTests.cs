/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Workflows.Tests
 * File: WorkflowConcurrencyIntegrationTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideGenerator.Application.Generation.Services;
using SlideGenerator.Application.Workflows.Messages;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Domain.Generation.Recipes;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;
using Xunit;

namespace SlideGenerator.Infrastructure.Workflows.Tests.Integration;

/// <summary>
///     Two workflows of three jobs each run concurrently through the real runtime and the real
///     <c>JobGate</c>: the shared cap (<c>MaxConcurrentJobs</c>) holds across workflows, not just within one, and
///     every job still completes.
/// </summary>
public sealed class WorkflowConcurrencyIntegrationTests
{
	private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(120);

	/// <summary>
	///     With a cap of 2 and 6 jobs in two workflows, the jobs whose latest published status is Running never
	///     exceed 2 across both workflows combined, and all 6 reach Complete.
	/// </summary>
	[Fact(DisplayName = "INTEGRATION: (a) cross-workflow MaxConcurrentJobs cap")]
	public async Task TwoWorkflowsThreeJobs_MaxConcurrentJobsTwo_NeverExceedsTwoRunningJobsAndAllComplete()
	{
		if (!WorkflowTestHarness.HasLicense())
			Assert.Skip("SYNCFUSION_LICENSE_KEY not set: add the secret to run this integration test");

		await using var harness = new WorkflowTestHarness();
		harness.Settings.MaxConcurrentJobs = 2;

		var workflows = new List<GenerationWorkflow>();
		for (var w = 0; w < 2; w++)
		{
			var specs = Enumerable.Range(0, 3)
				.Select(_ => harness.BuildSpec(rowRange: new IndexRangeFilter(1, 3)))
				.ToList();
			workflows.Add(await harness.StartAsync(specs, $"wf-{w}"));
		}

		foreach (var workflow in workflows)
			await workflow.WaitIdleAsync().WaitAsync(TestTimeout, TestContext.Current.CancellationToken);

		// Replay the status changes in publish order: the jobs whose latest status is Running are exactly the
		// jobs simultaneously inside SlideJob (a job publishes its terminal status before it releases its slot).
		var latest = new Dictionary<(WorkflowId, int), JobStatus>();
		var peak = 0;
		foreach (var change in harness.Events.All.OfType<JobStatusChanged>())
		{
			latest[(change.Id, change.Job)] = change.Status;
			peak = Math.Max(peak, latest.Values.Count(status => status == JobStatus.Running));
		}

		peak.Should().BeLessThanOrEqualTo(2, "MaxConcurrentJobs=2 must hold across both workflows");
		foreach (var workflow in workflows)
		{
			workflow.Jobs.Should().OnlyContain(job => job.Status == JobStatus.Complete,
				$"every job must reach Complete despite the cap. Log:\n{harness.ReadLog(workflow.Id)}");
			workflow.Status.Should().Be(WorkflowStatus.Complete);
		}
	}
}