/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Generation
 * File: SlideGenerationWorkflow.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Storage;
using Microsoft.Extensions.Logging;

using SlideGenerator.Application.Generation.Jobs;
using SlideGenerator.Application.Generation.Persistence;
using SlideGenerator.Application.Generation.Progress;
using SlideGenerator.Application.Workflows;
using SlideGenerator.Domain.Generation.Jobs;
using SlideGenerator.Domain.Generation.Workflows;
namespace SlideGenerator.Application.Generation.Workflows;

/// <summary>
///     The workflow for one <see cref="Request" />: runs every one of its jobs (one per worksheet/presentation
///     pair) concurrently, each through a <see cref="JobExecutor" /> and each throttled by the shared
///     <see cref="JobGate" />. The only place a <see cref="JobStatus" /> is assigned to a <see cref="JobSnapshot" />.
/// </summary>
/// <remarks>
///     A job that fails is marked <see cref="JobStatus.Error" /> and does not stop its siblings; cancelling the
///     workflow marks every job that has not finished <see cref="JobStatus.Cancelled" /> and rethrows so the engine
///     reports the workflow itself as cancelled. Pause is cooperative and workflow-wide: every job checkpoints
///     through the same <see cref="IWorkflowContext{TState}" />.
/// </remarks>
internal sealed class SlideGenerationWorkflow(
    IJobsRepository jobsRepository,
    JobExecutor jobExecutor,
    JobGate jobGate,
    ImageCacheFactory imageCacheFactory,
    IFileStore files,
    IEventBus eventBus,
    ILogger<SlideGenerationWorkflow> logger) : IWorkflowRunner<WorkflowSnapshot>
{
    /// <inheritdoc />
    public async Task<WorkflowSnapshot> RunAsync(
        WorkflowSnapshot state, IWorkflowContext<WorkflowSnapshot> context, CancellationToken ct)
    {
        var workflowLogger = context is IScopedLoggerContext scoped ? scoped.Logger : logger;
        var jobs = await jobsRepository.GetByWorkflowIdAsync(state.WorkflowId, ct).ConfigureAwait(false);

        // One image cache for the whole workflow — shared by every job. Disposed when this RunAsync unwinds,
        // so a paused workflow keeps its downloads (a pause does not unwind us) and a finished/cancelled/faulted
        // run cleans the folder up. Crash-resume is handled separately: an orphaned folder is re-used by
        // WorkflowController.InitializeAsync via DeleteOrphans (which keeps the active set).
        using var images = imageCacheFactory.Create(state.WorkflowId);

        // Pending/Running/Paused rows are unfinished: a fresh workflow has only Pending ones, a resumed one may
        // have jobs part-way through (Phase + CurrentIndex say where to continue).
        var unfinished = jobs.Where(j => j.JobStatus is JobStatus.Pending or JobStatus.Running or JobStatus.Paused);
        await Task.WhenAll(unfinished.Select(job =>
            Task.Run(() => RunJobAsync(job, context, images, workflowLogger, ct), CancellationToken.None))).ConfigureAwait(false);

        return state with { Timestamp = DateTimeOffset.UtcNow };
    }

    private async Task RunJobAsync(
        JobSnapshot job, IWorkflowContext<WorkflowSnapshot> context, ImageCache images,
        ILogger workflowLogger, CancellationToken ct)
    {
        using var jobScope = workflowLogger.BeginScope(new Dictionary<string, object> { ["JobId"] = job.JobId });
        var jobContext = new JobContext(job, context, images, workflowLogger, this, eventBus);
        var completed = false;
        try
        {
            using var lease = await jobGate.AcquireAsync(ct).ConfigureAwait(false);

            // A job that was queued for a slot while the workflow was paused must not start until it resumes.
            await context.CheckpointAsync(ct).ConfigureAwait(false);

            var final = await jobExecutor.RunAsync(job, jobContext, ct).ConfigureAwait(false);
            await PersistAndPublishAsync(final with { JobStatus = JobStatus.Complete, Timestamp = DateTimeOffset.UtcNow },
                true, CancellationToken.None).ConfigureAwait(false);
            completed = true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            await PersistAndPublishAsync(
                jobContext.Last with { JobStatus = JobStatus.Cancelled, Timestamp = DateTimeOffset.UtcNow },
                true, CancellationToken.None).ConfigureAwait(false);
            throw;
        }
        catch (Exception ex)
        {
            workflowLogger.LogError(ex, "Job {JobId} failed.", job.JobId);
            await PersistAndPublishAsync(
                jobContext.Last with { JobStatus = JobStatus.Error, Timestamp = DateTimeOffset.UtcNow },
                true, CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            // A job that never completed must not leave its working file behind (a crash never reaches this
            // point, so a crashed job keeps the .partial file it can resume from). The shared image cache's
            // download folder is removed by its own Dispose when RunAsync unwinds.
            if (!completed) JobOutput.DiscardPartial(files, job.Specification.OutputPath, workflowLogger);
        }
    }

    private async Task PersistAndPublishAsync(JobSnapshot snapshot, bool durable, CancellationToken ct)
    {
        jobsRepository.Enqueue(snapshot);
        if (durable) await jobsRepository.FlushAsync(ct).ConfigureAwait(false);
        eventBus.Publish(snapshot);
    }

    /// <summary>Bridges one job to its workflow: reports persist/publish its snapshot, checkpoints use the workflow's gate.</summary>
    private sealed class JobContext(
        JobSnapshot initial, IWorkflowContext<WorkflowSnapshot> workflow, ImageCache images, ILogger logger,
        SlideGenerationWorkflow owner, IEventBus eventBus) : IJobContext
    {
        private readonly Lock _lock = new();
        private JobSnapshot _last = initial;

        /// <summary>The last state this job reported (or its initial state if it never reported).</summary>
        public JobSnapshot Last
        {
            get
            {
                lock (_lock)
                {
                    return _last;
                }
            }
        }

        public bool IsResume => workflow.IsResume;

        public ILogger Logger => logger;

        public ImageCache Images => images;

        public Task ReportAsync(JobSnapshot state, bool durable = false, CancellationToken ct = default)
        {
            var running = state with { JobStatus = JobStatus.Running };
            lock (_lock)
            {
                _last = running;
            }

            return owner.PersistAndPublishAsync(running, durable, ct);
        }

        /// <summary>
        ///     Publishes live progress only — deliberately does not touch <see cref="_last" /> (so a cancellation
        ///     or crash still reports the last durably-persisted state) and never enqueues it for persistence.
        /// </summary>
        public void Publish(JobSnapshot state)
        {
            eventBus.Publish(state with { JobStatus = JobStatus.Running });
        }

        public Task CheckpointAsync(CancellationToken ct)
        {
            return workflow.CheckpointAsync(ct);
        }
    }
}
