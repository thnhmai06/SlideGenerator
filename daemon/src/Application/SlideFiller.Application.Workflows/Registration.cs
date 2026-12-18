/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Workflows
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
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Application.Storage.Ports;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Application.Workflows.Models;
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Application.Workflows.Services;
using SlideFiller.Domain.Workflows.Workflows;

namespace SlideFiller.Application.Workflows;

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
			var events = provider.GetRequiredService<IEventPublisher>();

			string LogPath(WorkflowId id)
			{
				return WorkflowLog.PathOf(workspace.WorkflowLogFolder, id);
			}

			return new WorkflowContext(
				provider.GetRequiredService<TimeProvider>(),
				provider.GetRequiredService<IWorkflowStore>(),
				provider.GetRequiredService<IStateCodec>(),
				events,
				provider.GetRequiredService<JobGate>(),
				id => logs.CreateFile(LogPath(id), WorkflowLog.Scopes,
					entry => events.Publish(new WorkflowLogWritten(id, entry))),
				id => files.DeleteFile(LogPath(id)));
		});
		services.AddSingleton<Runtime>();
		return services;
	}
}