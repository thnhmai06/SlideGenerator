/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Domain.Workflows.Tests
 * File: WorkflowTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;
using Xunit;

namespace SlideGenerator.Domain.Workflows.Tests.Unit;

/// <summary>Unit tests for the rules of the Domain <see cref="Workflow" />.</summary>
public sealed class WorkflowTests
{
	private static Workflow Create()
	{
		return new Workflow(WorkflowId.New(), "test", "test", new object());
	}

	/// <summary>
	///     A job waits for its dependency, becomes ready once it is complete, and is skipped when it failed.
	/// </summary>
	[Fact]
	public void Evaluate_DependencyStatus_DecidesReadiness()
	{
		var workflow = Create();
		var first = workflow.Add(new Job("a"));
		var second = workflow.Add(new Job("b"), [first]);

		workflow.Evaluate(second).Should().Be(JobReadiness.Wait);
		workflow.SetJobStatus(first, JobStatus.Complete);
		workflow.Evaluate(second).Should().Be(JobReadiness.Ready);
		workflow.SetJobStatus(first, JobStatus.Failed);
		workflow.Evaluate(second).Should().Be(JobReadiness.Skip);
	}

	/// <summary>Progress counts the complete jobs; the status decides which control requests are allowed.</summary>
	[Fact]
	public void Progress_AndControlRules_FollowTheStatuses()
	{
		var workflow = Create();
		var job = workflow.Add(new Job("a"));
		workflow.Add(new Job("b"));

		workflow.SetStatus(WorkflowStatus.Running, default);
		workflow.CanPause.Should().BeTrue();
		workflow.CanResume.Should().BeFalse();
		workflow.SetJobStatus(job, JobStatus.Complete);
		workflow.Progress.Should().Be(new WorkflowProgress(1, 2));

		workflow.SetStatus(WorkflowStatus.Paused, default);
		workflow.CanResume.Should().BeTrue();
		workflow.SetStatus(WorkflowStatus.Complete, DateTimeOffset.UnixEpoch);
		workflow.CanStop.Should().BeFalse();
		workflow.Finished.Should().Be(DateTimeOffset.UnixEpoch);
	}
}
