/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Workflows
 * File: Registration.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SlideGenerator.Application.Logging.Ports;
using SlideGenerator.Application.Storage.Ports;
using SlideGenerator.Application.Workflows.Models;
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Application.Workflows;

/// <summary>Registers the workflow runtime into the dependency injection container.</summary>
public static class Registration
{
	/// <summary>
	///     Adds the <see cref="Runtime" /> and the <see cref="WorkflowContext" /> it hands to workflows. Needs a
	///     <see cref="JobGate" />, an <see cref="IWorkflowStore" />, an <see cref="IStateCodec" />, an
	///     <see cref="IEventPublisher" />, an <see cref="IFileLoggerFactory" />, an <see cref="IWorkspace" />, an
	///     <see cref="IFileStore" /> and every module's <see cref="IWorkflowFactory" /> from the container.
	/// </summary>
	/// <returns>The updated service collection.</returns>
	public static IServiceCollection AddWorkflowRuntime(this IServiceCollection services)
	{
		services.TryAddSingleton(TimeProvider.System);
		services.AddSingleton(provider =>
		{
			var logs = provider.GetRequiredService<IFileLoggerFactory>();
			var workspace = provider.GetRequiredService<IWorkspace>();
			var files = provider.GetRequiredService<IFileStore>();
			string LogPath(WorkflowId id)
			{
				return Path.Combine(workspace.WorkflowLogFolder, $"{id.Value}.log");
			}

			return new WorkflowContext(
				provider.GetRequiredService<TimeProvider>(),
				provider.GetRequiredService<IWorkflowStore>(),
				provider.GetRequiredService<IStateCodec>(),
				provider.GetRequiredService<IEventPublisher>(),
				provider.GetRequiredService<JobGate>(),
				id => logs.CreateFile(LogPath(id), WorkflowLog.Scopes),
				id => files.DeleteFile(LogPath(id)));
		});
		services.AddSingleton<Runtime>();
		return services;
	}
}
