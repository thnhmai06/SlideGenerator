/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows.Tests
 * File: WorkflowTransitionTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Domain.Workflows.Workflows;
using Xunit;

namespace SlideGenerator.Application.Workflows.Tests;

/// <summary>Tests of the status transitions and pause/stop requests of a live workflow, without a runner.</summary>
public sealed class WorkflowTransitionTests
{
	private static TestWorkflow Running()
	{
		var workflow = new TestWorkflow("transition");
		workflow.TryBegin(WorkflowStatus.Pending);
		return workflow;
	}

	/// <summary>A run cannot begin from a status other than the one asked for, and the status stays.</summary>
	[Fact]
	public void TryBegin_WrongStatus_ReturnsFalseAndKeepsStatus()
	{
		var workflow = new TestWorkflow("transition");

		var begun = workflow.TryBegin(WorkflowStatus.Paused);

		begun.Should().BeFalse();
		workflow.Status.Should().Be(WorkflowStatus.Pending);
	}

	/// <summary>A pending workflow begins running.</summary>
	[Fact]
	public void TryBegin_FromPending_Runs()
	{
		var workflow = new TestWorkflow("transition");

		var begun = workflow.TryBegin(WorkflowStatus.Pending);

		begun.Should().BeTrue();
		workflow.Status.Should().Be(WorkflowStatus.Running);
	}

	/// <summary>A resumed run starts with no pause or stop reason left over from the earlier run.</summary>
	[Fact]
	public void TryBegin_AfterPause_ResetsReason()
	{
		var workflow = Running();
		workflow.TryRequest(StopReason.Pause, out _);
		workflow.SetStatus(WorkflowStatus.Paused, default);

		workflow.TryBegin(WorkflowStatus.Paused);

		workflow.Reason.Should().Be(StopReason.None);
	}

	/// <summary>A second pause request while the first is unwinding is refused.</summary>
	[Fact]
	public void TryRequest_PauseTwice_RefusesSecond()
	{
		var workflow = Running();

		var first = workflow.TryRequest(StopReason.Pause, out _);
		var second = workflow.TryRequest(StopReason.Pause, out _);

		(first, second).Should().Be((true, false));
		workflow.Reason.Should().Be(StopReason.Pause);
	}

	/// <summary>A pause request after a stop was requested is refused and the reason stays Stop.</summary>
	[Fact]
	public void TryRequest_PauseAfterStop_IsRefused()
	{
		var workflow = Running();
		workflow.TryRequest(StopReason.Stop, out _);

		var allowed = workflow.TryRequest(StopReason.Pause, out _);

		allowed.Should().BeFalse();
		workflow.Reason.Should().Be(StopReason.Stop);
	}

	/// <summary>A stop request after a pause was requested overrides it.</summary>
	[Fact]
	public void TryRequest_StopAfterPause_IsAllowed()
	{
		var workflow = Running();
		workflow.TryRequest(StopReason.Pause, out _);

		var allowed = workflow.TryRequest(StopReason.Stop, out _);

		allowed.Should().BeTrue();
		workflow.Reason.Should().Be(StopReason.Stop);
	}

	/// <summary>A second stop request is refused.</summary>
	[Fact]
	public void TryRequest_StopTwice_RefusesSecond()
	{
		var workflow = Running();

		var first = workflow.TryRequest(StopReason.Stop, out _);
		var second = workflow.TryRequest(StopReason.Stop, out _);

		(first, second).Should().Be((true, false));
	}

	/// <summary>A request is idle (nothing to unwind) unless the workflow is running.</summary>
	[Theory]
	[InlineData(WorkflowStatus.Pending, true)]
	[InlineData(WorkflowStatus.Paused, true)]
	[InlineData(WorkflowStatus.Running, false)]
	public void TryRequest_Stop_ReportsIdleOnlyWhenNotRunning(WorkflowStatus status, bool expected)
	{
		var workflow = new TestWorkflow("transition");
		workflow.SetStatus(status, default);

		workflow.TryRequest(StopReason.Stop, out var idle);

		idle.Should().Be(expected);
	}

	/// <summary>A finished workflow refuses both pause and stop.</summary>
	[Theory]
	[InlineData(StopReason.Pause, WorkflowStatus.Complete)]
	[InlineData(StopReason.Pause, WorkflowStatus.Failed)]
	[InlineData(StopReason.Pause, WorkflowStatus.Cancelled)]
	[InlineData(StopReason.Stop, WorkflowStatus.Complete)]
	[InlineData(StopReason.Stop, WorkflowStatus.Failed)]
	[InlineData(StopReason.Stop, WorkflowStatus.Cancelled)]
	public void TryRequest_FinishedWorkflow_IsRefused(StopReason reason, WorkflowStatus status)
	{
		var workflow = new TestWorkflow("transition");
		workflow.SetStatus(status, default);

		workflow.TryRequest(reason, out _).Should().BeFalse();
	}

	/// <summary>A request that is neither pause nor stop is never allowed.</summary>
	[Fact]
	public void TryRequest_None_IsRefused()
	{
		Running().TryRequest(StopReason.None, out _).Should().BeFalse();
	}

	/// <summary>A child takes the parent's pause or stop reason, so its jobs end the way the parent's do.</summary>
	[Theory]
	[InlineData(StopReason.Pause)]
	[InlineData(StopReason.Stop)]
	public void InheritReason_ParentRequested_CopiesReason(StopReason reason)
	{
		var parent = Running();
		parent.TryRequest(reason, out _);
		var child = new TestWorkflow("child");

		child.InheritReason(parent);

		child.Reason.Should().Be(reason);
	}
}
