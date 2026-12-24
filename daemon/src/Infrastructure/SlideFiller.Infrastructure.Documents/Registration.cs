/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents
 * File: Registration.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SlideFiller.Application.Documents.Ports;
using SlideFiller.Infrastructure.Documents.Services;
using Syncfusion.Licensing;
using MustacheEngine = SlideFiller.Infrastructure.Documents.Services.MustacheEngine;

namespace SlideFiller.Infrastructure.Documents;

/// <summary>
///     Provides extension methods to register document-related services.
/// </summary>
public static class Registration
{
	/// <summary>
	///     Registers document services and activates the Syncfusion license, which only the slide previews need.
	/// </summary>
	/// <param name="services">The service collection to add services to.</param>
	/// <returns>The updated service collection.</returns>
	public static IServiceCollection AddDocumentServices(this IServiceCollection services)
	{
		var licenseKey = SyncfusionLicense.Key;
		if (!string.IsNullOrWhiteSpace(licenseKey) && licenseKey != "empty")
			SyncfusionLicenseProvider.RegisterLicense(licenseKey);

		services.AddSingleton<IWorkbookService, ExcelWorkbookService>();
		services.AddSingleton<IPresentationService, OpenXmlPresentationService>();
		services.AddSingleton<IPresentationStore, PresentationStore>();
		services.AddSingleton<ISlideRenderer, SfSlideRenderer>();
		services.AddSingleton<ITemplateEngine>(sp => new MustacheEngine(
			sp.GetService<ILogger<MustacheEngine>>()));

		return services;
	}
}