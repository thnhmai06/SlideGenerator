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
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Domain.Workflows;
using SlideGenerator.Domain.Workflows.Workflows;

namespace SlideGenerator.Application.Workflows;

/// <summary>Registers a <see cref="IWorkflowEngine{TKey,TState}" /> into the dependency injection container.</summary>
public static class Registration
{
	/// <summary>
	///     Adds <see cref="WorkflowEngine{TKey,TState}" /> as the <see cref="IWorkflowEngine{TKey,TState}" /> for the
	///     given <typeparamref name="TKey" />/<typeparamref name="TState" /> pair. The caller must separately
	///     register <see cref="IWorkflowObserver{TKey,TState}" /> for
	///     the same pair.
	/// </summary>
	/// <returns>The updated service collection.</returns>
	public static IServiceCollection AddWorkflowEngine<TKey, TState>(this IServiceCollection services)
		where TKey : notnull
	{
		services.AddSingleton<IWorkflowEngine<TKey, TState>, WorkflowEngine<TKey, TState>>();
		return services;
	}

	/// <summary>
	///     Adds the job layer: the workflow that runs the jobs of a workflow concurrently, its observer, crash-resume,
	///     and the controller. Needs a <see cref="JobGate" />, an <see cref="IJobRunner" /> and the repositories from
	///     the container.
	/// </summary>
	public static IServiceCollection AddJobWorkflows(this IServiceCollection services)
	{
		services.AddSingleton<JobsWorkflow>();
		services.AddSingleton<IWorkflowObserver<string, WorkflowSnapshot>, WorkflowObserver>();
		services.AddSingleton<IWorkflowResumeSource<string, WorkflowSnapshot>, JobsResumeSource>();
		services.AddWorkflowEngine<string, WorkflowSnapshot>();
		services.AddSingleton<IWorkflowController, WorkflowController>();
		return services;
	}
}