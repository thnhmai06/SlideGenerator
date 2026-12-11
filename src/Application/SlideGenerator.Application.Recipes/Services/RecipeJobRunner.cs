/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Recipes
 * File: RecipeJobRunner.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.Logging;
using SlideGenerator.Application.Recipes.Logic;
using SlideGenerator.Application.Recipes.Ports;
using SlideGenerator.Application.Storage.Ports;
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Domain.Workflows;
using SlideGenerator.Domain.Workflows.Jobs;

namespace SlideGenerator.Application.Recipes.Services;

/// <summary>
///     Runs the jobs of a workflow as the generation of one output file each. The scope of a workflow holds the
///     image cache every one of its jobs shares.
/// </summary>
internal sealed class RecipeJobRunner(
	JobExecutor executor,
	ImageCacheFactory imageCacheFactory,
	IPlanCodec codec,
	IFileStore files) : IJobRunner
{
	/// <inheritdoc />
	public IJobScope BeginWorkflow(string workflowId)
	{
		return new Scope(executor, imageCacheFactory.Create(workflowId), codec, files);
	}

	/// <inheritdoc />
	public void DeleteOrphans(IReadOnlySet<string> activeWorkflowIds)
	{
		imageCacheFactory.DeleteOrphans(activeWorkflowIds);
	}

	private sealed class Scope(JobExecutor executor, ImageCache images, IPlanCodec codec, IFileStore files) : IJobScope
	{
		public Task<JobSnapshot> RunAsync(JobSnapshot initial, IJobContext context, CancellationToken ct)
		{
			return executor.RunAsync(initial, context, images, ct);
		}

		public void Abandon(JobSnapshot job, ILogger logger)
		{
			JobOutput.DiscardPartial(files, codec.Read(job.Payload).OutputPath, logger);
		}

		public void Dispose()
		{
			images.Dispose();
		}
	}
}