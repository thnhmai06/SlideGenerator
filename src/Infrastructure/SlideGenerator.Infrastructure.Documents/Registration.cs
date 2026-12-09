/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents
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

using Syncfusion.Licensing;

using SlideGenerator.Application.Documents.Presentations;
using SlideGenerator.Application.Documents.Templates;
using SlideGenerator.Application.Documents.Workbooks;
using SlideGenerator.Infrastructure.Documents.Presentations;
using SlideGenerator.Infrastructure.Documents.Templates;
using SlideGenerator.Infrastructure.Documents.Workbooks;

namespace SlideGenerator.Infrastructure.Documents;

/// <summary>
///     Provides extension methods to register document-related services.
/// </summary>
public static class Registration
{
    /// <summary>
    ///     Registers document services and activates the Syncfusion license.
    ///     License validation warnings are emitted by <see cref="SfWorkbookOpener" /> and
    ///     <see cref="SfPresentationOpener" /> on first use via their injected loggers.
    /// </summary>
    /// <param name="services">The service collection to add services to.</param>
    /// <returns>The updated service collection.</returns>
    public static IServiceCollection AddDocumentServices(this IServiceCollection services)
    {
        var licenseKey = SyncfusionLicense.Key;
        if (!string.IsNullOrWhiteSpace(licenseKey) && licenseKey != "empty")
            SyncfusionLicenseProvider.RegisterLicense(licenseKey);

        services.AddSingleton<IWorkbookOpener, SfWorkbookOpener>();
        services.AddSingleton<IPresentationOpener, SfPresentationOpener>();
        services.AddSingleton<SfPresentationWriter>();
        services.AddSingleton<IPresentationWriter>(sp => sp.GetRequiredService<SfPresentationWriter>());
        services.AddSingleton<ISlideRenderer>(sp => sp.GetRequiredService<SfPresentationWriter>());
        services.AddSingleton<IWorkbookWriter, SfWorkbookWriter>();
        services.AddSingleton<ITemplateEngine>(sp => new MustacheEngine(
            sp.GetService<ILogger<MustacheEngine>>()));
        services.AddSingleton<TextComposer, TextComposer>();

        return services;
    }
}