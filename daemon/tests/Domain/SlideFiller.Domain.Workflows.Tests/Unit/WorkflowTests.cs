/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Workflows.Tests
 * File: WorkflowTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Domain.Workflows.Workflows;
using Xunit;

namespace SlideFiller.Domain.Workflows.Tests.Unit;

/// <summary>Unit tests for the rules of the Domain <see cref="Workflow" />.</summary>
public sealed class WorkflowTests
{
	private static Workflow Create()
	{
		return new Workflow(WorkflowId.New(), "test", "test", new object());
	}

	/// <summary>Progress counts the complete jobs, and finishing stamps the time.</summary>
	[Fact]
	public void Progress_AndFinished_FollowTheStatuses()
	{
		var workflow = Create();
		var job = workflow.Add(new Job("a"));
		workflow.Add(new Job("b"));

		workflow.SetStatus(WorkflowStatus.Running, default);
		workflow.SetJobStatus(job, JobStatus.Complete);
		workflow.Progress.Should().Be(new WorkflowProgress(1, 2));

		workflow.SetStatus(WorkflowStatus.Complete, DateTimeOffset.UnixEpoch);
		workflow.Finished.Should().Be(DateTimeOffset.UnixEpoch);
	}

	/// <summary>Jobs added to a workflow get the indexes 0, 1, 2 in the order they were added.</summary>
	[Fact]
	public void Add_ThreeJobs_AssignsIndexesInOrder()
	{
		var workflow = Create();

		var jobs = new[] { workflow.Add(new Job("a")), workflow.Add(new Job("b")), workflow.Add(new Job("c")) };

		jobs.Select(job => job.Index).Should().Equal(0, 1, 2);
		workflow.Jobs.Should().Equal(jobs);
	}

	/// <summary>A job that already belongs to a workflow cannot be added again, even to another workflow.</summary>
	[Fact]
	public void Add_JobAlreadyInWorkflow_Throws()
	{
		var job = new Job("a");
		Create().Add(job);

		var act = () => Create().Add(job);

		act.Should().Throw<InvalidOperationException>();
	}

	/// <summary>A job's status is written only through its own workflow.</summary>
	[Fact]
	public void SetJobStatus_JobOfOtherWorkflow_Throws()
	{
		var foreign = Create().Add(new Job("foreign"));

		var act = () => Create().SetJobStatus(foreign, JobStatus.Running);

		act.Should().Throw<ArgumentException>();
	}

	/// <summary>The first terminal status stamps the finish time.</summary>
	[Theory]
	[InlineData(WorkflowStatus.Complete)]
	[InlineData(WorkflowStatus.Cancelled)]
	public void SetStatus_Terminal_StampsFinished(WorkflowStatus status)
	{
		var workflow = Create();

		workflow.SetStatus(status, DateTimeOffset.UnixEpoch);

		workflow.Finished.Should().Be(DateTimeOffset.UnixEpoch);
	}

	/// <summary>A second terminal status does not overwrite the finish time.</summary>
	[Fact]
	public void SetStatus_SecondTerminal_KeepsFirstFinished()
	{
		var workflow = Create();
		workflow.SetStatus(WorkflowStatus.Complete, DateTimeOffset.UnixEpoch);

		workflow.SetStatus(WorkflowStatus.Cancelled, DateTimeOffset.UnixEpoch.AddDays(1));

		workflow.Finished.Should().Be(DateTimeOffset.UnixEpoch);
	}

	/// <summary>A status that is not terminal leaves the finish time empty.</summary>
	[Theory]
	[InlineData(WorkflowStatus.Pending)]
	[InlineData(WorkflowStatus.Running)]
	[InlineData(WorkflowStatus.Paused)]
	[InlineData(WorkflowStatus.Failed)]
	public void SetStatus_NotTerminal_LeavesFinishedNull(WorkflowStatus status)
	{
		var workflow = Create();

		workflow.SetStatus(status, DateTimeOffset.UnixEpoch);

		workflow.Finished.Should().BeNull();
	}

	/// <summary>The creation time is stamped once; a later stamp does not change it.</summary>
	[Fact]
	public void MarkCreated_Twice_KeepsFirstTime()
	{
		var workflow = Create();
		workflow.MarkCreated(DateTimeOffset.UnixEpoch);

		workflow.MarkCreated(DateTimeOffset.UnixEpoch.AddDays(1));

		workflow.Created.Should().Be(DateTimeOffset.UnixEpoch);
	}

	/// <summary>A restored workflow gets back its stored status, creation time and finish time.</summary>
	[Fact]
	public void Restore_StoredValues_AreApplied()
	{
		var workflow = Create();
		var created = DateTimeOffset.UnixEpoch;
		var finished = created.AddHours(1);

		workflow.Restore(WorkflowStatus.Failed, created, finished);

		workflow.Status.Should().Be(WorkflowStatus.Failed);
		workflow.Created.Should().Be(created);
		workflow.Finished.Should().Be(finished);
	}

	/// <summary>A workflow at rest is Failed when any job failed, whatever the others did.</summary>
	[Theory]
	[InlineData(JobStatus.Complete)]
	[InlineData(JobStatus.Cancelled)]
	[InlineData(JobStatus.Paused)]
	public void Outcome_AnyJobFailed_IsFailed(JobStatus other)
	{
		var workflow = Create();
		workflow.SetJobStatus(workflow.Add(new Job("a")), other);
		workflow.SetJobStatus(workflow.Add(new Job("b")), JobStatus.Failed);

		workflow.Outcome.Should().Be(WorkflowStatus.Failed);
	}

	/// <summary>Without a failure, an unfinished job keeps the workflow paused; with only cancelled jobs it is cancelled.</summary>
	[Theory]
	[InlineData(JobStatus.Paused, WorkflowStatus.Paused)]
	[InlineData(JobStatus.Pending, WorkflowStatus.Paused)]
	[InlineData(JobStatus.Cancelled, WorkflowStatus.Cancelled)]
	public void Outcome_NothingFailedOrComplete_DependsOnWhatIsLeft(JobStatus other, WorkflowStatus expected)
	{
		var workflow = Create();
		workflow.SetJobStatus(workflow.Add(new Job("a")), JobStatus.Cancelled);
		workflow.SetJobStatus(workflow.Add(new Job("b")), other);

		workflow.Outcome.Should().Be(expected);
	}

	/// <summary>A workflow with a complete job and nothing left to do is Complete, even when other jobs were cancelled.</summary>
	[Fact]
	public void Outcome_NoJobFailed_IsComplete()
	{
		var workflow = Create();
		workflow.SetJobStatus(workflow.Add(new Job("a")), JobStatus.Complete);
		workflow.SetJobStatus(workflow.Add(new Job("b")), JobStatus.Cancelled);

		workflow.Outcome.Should().Be(WorkflowStatus.Complete);
	}

	/// <summary>Progress counts only the complete jobs against the number of jobs.</summary>
	[Fact]
	public void Progress_OnlyCompleteJobs_AreCounted()
	{
		var workflow = Create();
		foreach (var status in new[] { JobStatus.Complete, JobStatus.Cancelled, JobStatus.Failed, JobStatus.Complete })
			workflow.SetJobStatus(workflow.Add(new Job("j")), status);

		workflow.Progress.Should().Be(new WorkflowProgress(2, 4));
	}
}