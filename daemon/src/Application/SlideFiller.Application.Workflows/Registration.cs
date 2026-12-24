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
using SlideFiller.Application.Workflows.Services;

namespace SlideFiller.Application.Workflows;

/// <summary>Registers the workflow runtime into the dependency injection container.</summary>
public static class Registration
{
	/// <summary>
	///     Adds the <see cref="Runtime" />. Needs an <c>IWorkflowStore</c>, an <c>IStateCodec</c>, an
	///     <c>IEventPublisher</c>, an <c>IRunLogFactory</c>, a <c>PlaceLimit</c>, an <c>IWorkspace</c>, an
	///     <c>IFileStore</c> and every module's <c>IWorkflowFactory</c> from the container.
	/// </summary>
	/// <returns>The updated service collection.</returns>
	public static IServiceCollection AddWorkflowRuntime(this IServiceCollection services)
	{
		services.TryAddSingleton(TimeProvider.System);
		services.AddSingleton<Runtime>();
		return services;
	}
}