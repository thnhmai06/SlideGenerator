/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Workflows.Tests
 * File: WorkflowFailureIntegrationTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Domain.Generation.Jobs;
using SlideGenerator.Domain.Generation.Recipes;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;
using Xunit;

namespace SlideGenerator.Infrastructure.Workflows.Tests.Integration;

/// <summary>
///     Failure isolation: one job of the workflow fails (its worksheet does not exist, which <c>SlideJob</c>
///     rejects before any row is processed); its siblings still complete and the workflow ends Failed.
/// </summary>
public sealed class WorkflowFailureIntegrationTests
{
	private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(60);

	/// <summary>The middle of three jobs names a missing sheet: it fails, the others complete, the workflow fails.</summary>
	[Fact(DisplayName = "INTEGRATION: (c) one failing job, siblings complete, workflow fails")]
	public async Task OneFailingJob_SiblingsComplete_WorkflowFails()
	{
		if (!WorkflowTestHarness.HasLicense())
			Assert.Skip("SYNCFUSION_LICENSE_KEY not set: add the secret to run this integration test");

		await using var harness = new WorkflowTestHarness();
		harness.Settings.MaxConcurrentJobs = 3;

		var workflow = await harness.StartAsync(
		[
			harness.BuildSpec(rowRange: new IndexRangeFilter(1, 3)),
			harness.BuildSpec("NonExistent", new IndexRangeFilter(1, 3)),
			harness.BuildSpec(rowRange: new IndexRangeFilter(1, 3))
		], "one-fails");
		await workflow.WaitIdleAsync().WaitAsync(TestTimeout, TestContext.Current.CancellationToken);

		workflow.Jobs.Select(job => job.Status).Should()
			.Equal(JobStatus.Complete, JobStatus.Failed, JobStatus.Complete);
		workflow.Slides[0].State.Phase.Should().Be(GenerationPhase.Done);
		workflow.Slides[1].State.Phase.Should().Be(GenerationPhase.CreatingOutput,
			"the failing job threw before any phase advance");
		workflow.Status.Should().Be(WorkflowStatus.Failed);

		var stored = (await harness.Store.LoadAllAsync()).Single();
		stored.Workflow.Status.Should().Be(WorkflowStatus.Failed);
		stored.Jobs.Select(job => job.Status).Should()
			.Equal(JobStatus.Complete, JobStatus.Failed, JobStatus.Complete);
	}
}