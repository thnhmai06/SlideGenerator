/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Documents
 * File: Registration.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */


using Microsoft.Extensions.DependencyInjection;
using SlideGenerator.Application.Documents.Logic;

namespace SlideGenerator.Application.Documents;

/// <summary>Registers the document application services into the dependency injection container.</summary>
public static class Registration
{
	extension(IServiceCollection services)
	{
		/// <summary>Adds <see cref="TextComposer" />, which needs an <c>ITemplateEngine</c> from the infrastructure.</summary>
		/// <returns>The updated service collection.</returns>
		public IServiceCollection AddDocumentApplication()
		{
			services.AddSingleton<TextComposer>();
			return services;
		}
	}
}
