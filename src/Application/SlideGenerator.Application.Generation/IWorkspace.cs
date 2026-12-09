/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Generation
 * File: IWorkspace.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideGenerator.Application.Generation;

/// <summary>
///     Where the application keeps its working files; implemented by the host environment.
/// </summary>
public interface IWorkspace
{
    /// <summary>Gets the folder that holds one image-cache folder per workflow.</summary>
    string TempRoot { get; }

    /// <summary>Gets the folder that holds one <c>.log</c> file per workflow.</summary>
    string WorkflowLogFolder { get; }
}

/// <summary>
///     Names of the named <see cref="System.Net.Http.HttpClient" /> instances the application asks for.
/// </summary>
public static class HttpClients
{
    /// <summary>The client that downloads images; its handler carries the proxy setting.</summary>
    public const string Download = "SlideGenerator";
}
