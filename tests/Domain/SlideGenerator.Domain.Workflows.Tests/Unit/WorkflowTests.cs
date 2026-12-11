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

	/// <summary>A dependency must belong to the same workflow.</summary>
	[Fact]
	public void Add_DependencyFromOtherWorkflow_Throws()
	{
		var foreign = Create().Add(new Job("foreign"));

		var act = () => Create().Add(new Job("a"), [foreign]);

		act.Should().Throw<ArgumentException>();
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
	[InlineData(WorkflowStatus.Failed)]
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
		workflow.SetStatus(WorkflowStatus.Failed, DateTimeOffset.UnixEpoch);

		workflow.SetStatus(WorkflowStatus.Cancelled, DateTimeOffset.UnixEpoch.AddDays(1));

		workflow.Finished.Should().Be(DateTimeOffset.UnixEpoch);
	}

	/// <summary>A status that is not terminal leaves the finish time empty.</summary>
	[Theory]
	[InlineData(WorkflowStatus.Pending)]
	[InlineData(WorkflowStatus.Running)]
	[InlineData(WorkflowStatus.Paused)]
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

	/// <summary>A run that was not interrupted ends Failed when any job failed, whatever the others did.</summary>
	[Theory]
	[InlineData(JobStatus.Complete)]
	[InlineData(JobStatus.Skipped)]
	[InlineData(JobStatus.Cancelled)]
	public void Outcome_AnyJobFailed_IsFailed(JobStatus other)
	{
		var workflow = Create();
		workflow.SetJobStatus(workflow.Add(new Job("a")), other);
		workflow.SetJobStatus(workflow.Add(new Job("b")), JobStatus.Failed);

		workflow.Outcome.Should().Be(WorkflowStatus.Failed);
	}

	/// <summary>A run whose jobs are only complete, skipped or cancelled ends Complete.</summary>
	[Fact]
	public void Outcome_NoJobFailed_IsComplete()
	{
		var workflow = Create();
		workflow.SetJobStatus(workflow.Add(new Job("a")), JobStatus.Complete);
		workflow.SetJobStatus(workflow.Add(new Job("b")), JobStatus.Skipped);
		workflow.SetJobStatus(workflow.Add(new Job("c")), JobStatus.Cancelled);

		workflow.Outcome.Should().Be(WorkflowStatus.Complete);
	}

	/// <summary>Progress counts only the complete jobs against the number of jobs.</summary>
	[Fact]
	public void Progress_OnlyCompleteJobs_AreCounted()
	{
		var workflow = Create();
		foreach (var status in new[] { JobStatus.Complete, JobStatus.Skipped, JobStatus.Failed, JobStatus.Complete })
			workflow.SetJobStatus(workflow.Add(new Job("j")), status);

		workflow.Progress.Should().Be(new WorkflowProgress(2, 4));
	}

	/// <summary>Pause is allowed only while running, resume only while paused, stop while not finished.</summary>
	[Theory]
	[InlineData(WorkflowStatus.Pending, false, false, true)]
	[InlineData(WorkflowStatus.Running, true, false, true)]
	[InlineData(WorkflowStatus.Paused, false, true, true)]
	[InlineData(WorkflowStatus.Complete, false, false, false)]
	[InlineData(WorkflowStatus.Failed, false, false, false)]
	[InlineData(WorkflowStatus.Cancelled, false, false, false)]
	public void ControlRules_EachStatus_AllowTheRightRequests(WorkflowStatus status, bool pause, bool resume, bool stop)
	{
		var workflow = Create();
		workflow.SetStatus(status, default);

		(workflow.CanPause, workflow.CanResume, workflow.CanStop).Should().Be((pause, resume, stop));
	}

	/// <summary>A job that is not Pending or Paused has nothing left to schedule, so it waits.</summary>
	[Theory]
	[InlineData(JobStatus.Running)]
	[InlineData(JobStatus.Complete)]
	[InlineData(JobStatus.Failed)]
	[InlineData(JobStatus.Skipped)]
	[InlineData(JobStatus.Cancelled)]
	public void Evaluate_JobAlreadyStartedOrEnded_Waits(JobStatus status)
	{
		var workflow = Create();
		var job = workflow.Add(new Job("a"));
		workflow.SetJobStatus(job, status);

		workflow.Evaluate(job).Should().Be(JobReadiness.Wait);
	}

	/// <summary>A job without dependencies is ready, and so is a paused one whose dependencies are complete.</summary>
	[Theory]
	[InlineData(JobStatus.Pending)]
	[InlineData(JobStatus.Paused)]
	public void Evaluate_NoDependencies_IsReady(JobStatus status)
	{
		var workflow = Create();
		var job = workflow.Add(new Job("a"));
		workflow.SetJobStatus(job, status);

		workflow.Evaluate(job).Should().Be(JobReadiness.Ready);
	}

	/// <summary>A paused job whose dependencies are complete may start again.</summary>
	[Fact]
	public void Evaluate_PausedWithCompleteDependency_IsReady()
	{
		var workflow = Create();
		var first = workflow.Add(new Job("a"));
		var second = workflow.Add(new Job("b"), [first]);
		workflow.SetJobStatus(first, JobStatus.Complete);
		workflow.SetJobStatus(second, JobStatus.Paused);

		workflow.Evaluate(second).Should().Be(JobReadiness.Ready);
	}

	/// <summary>A dependency that was skipped or cancelled will never complete, so the dependent is skipped.</summary>
	[Theory]
	[InlineData(JobStatus.Skipped)]
	[InlineData(JobStatus.Cancelled)]
	public void Evaluate_DependencyWillNeverComplete_Skips(JobStatus status)
	{
		var workflow = Create();
		var first = workflow.Add(new Job("a"));
		var second = workflow.Add(new Job("b"), [first]);
		workflow.SetJobStatus(first, status);

		workflow.Evaluate(second).Should().Be(JobReadiness.Skip);
	}

	/// <summary>A dependency that has not finished yet makes the dependent wait.</summary>
	[Theory]
	[InlineData(JobStatus.Pending)]
	[InlineData(JobStatus.Running)]
	[InlineData(JobStatus.Paused)]
	public void Evaluate_DependencyNotFinished_Waits(JobStatus status)
	{
		var workflow = Create();
		var first = workflow.Add(new Job("a"));
		var second = workflow.Add(new Job("b"), [first]);
		workflow.SetJobStatus(first, status);

		workflow.Evaluate(second).Should().Be(JobReadiness.Wait);
	}

	/// <summary>A false condition skips the job, a true one lets it start.</summary>
	[Theory]
	[InlineData(false, JobReadiness.Skip)]
	[InlineData(true, JobReadiness.Ready)]
	public void Evaluate_Condition_DecidesSkipOrReady(bool condition, JobReadiness expected)
	{
		var workflow = Create();
		var job = workflow.Add(new Job("a"), when: () => condition);

		workflow.Evaluate(job).Should().Be(expected);
	}

	/// <summary>The condition is not asked while a dependency is still unfinished.</summary>
	[Fact]
	public void Evaluate_DependencyNotComplete_DoesNotCheckCondition()
	{
		var workflow = Create();
		var first = workflow.Add(new Job("a"));
		var asked = false;
		var second = workflow.Add(new Job("b"), [first], () => asked = true);

		workflow.Evaluate(second);

		asked.Should().BeFalse();
	}
}
