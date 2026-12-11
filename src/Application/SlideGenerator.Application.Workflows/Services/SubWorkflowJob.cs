/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: SubWorkflowJob.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.Logging;
using SlideGenerator.Application.Workflows.Messages;
using SlideGenerator.Application.Workflows.Models;
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Application.Workflows.Services;

/// <summary>
///     Runs a child <see cref="Workflow" /> as one job of its parent. The child's own jobs are transient: they are
///     neither persisted nor published, and a child that did not complete restarts from its first job.
/// </summary>
/// <param name="child">The child workflow.</param>
public sealed class SubWorkflowJob(Workflow child) : Job
{
	/// <summary>The child workflow.</summary>
	public Workflow Child { get; } = child;

	/// <inheritdoc />
	public override string Kind => "workflow.child";

	/// <summary>The child's jobs take the gate themselves; holding a slot here too could deadlock a small limit.</summary>
	internal override bool UsesGate => false;

	internal override JobProgress Progress => JobProgress.None;

	/// <inheritdoc />
	protected internal override async Task RunAsync(JobRun run, CancellationToken ct)
	{
		Child.Adopt(Workflow, Detached.Instance, Detached.Instance);
		using var _ = ct.Register(() => Child.Inherit(Workflow));

		var outcome = await Child.ExecuteAsync(ct).ConfigureAwait(false);
		if (outcome == WorkflowStatus.Failed)
			throw new InvalidOperationException($"Sub-workflow '{Child.Name}' failed.");
	}

	/// <inheritdoc />
	protected internal override ValueTask DiscardAsync(ILogger logger)
	{
		return Child.CancelJobsAsync();
	}

	internal override string WriteState(IStateCodec codec)
	{
		return "";
	}

	internal override void ReadState(IStateCodec codec, string json)
	{
	}

	/// <summary>The store and publisher of a child: they accept everything and keep nothing.</summary>
	private sealed class Detached : IWorkflowStore, IEventPublisher
	{
		public static Detached Instance { get; } = new();

		public Task AddAsync(WorkflowRecord workflow, IReadOnlyList<JobRecord> jobs)
		{
			return Task.CompletedTask;
		}

		public void Save(JobRecord job)
		{
		}

		public Task SaveNowAsync(JobRecord job)
		{
			return Task.CompletedTask;
		}

		public Task SetStatusAsync(WorkflowId id, WorkflowStatus status, DateTimeOffset? finished)
		{
			return Task.CompletedTask;
		}

		public Task<IReadOnlyList<(WorkflowRecord Workflow, IReadOnlyList<JobRecord> Jobs)>> LoadAllAsync()
		{
			return Task.FromResult<IReadOnlyList<(WorkflowRecord, IReadOnlyList<JobRecord>)>>([]);
		}

		public Task DeleteAsync(WorkflowId id)
		{
			return Task.CompletedTask;
		}

		public Task FlushAsync()
		{
			return Task.CompletedTask;
		}

		public void Publish(Event @event)
		{
		}
	}
}
