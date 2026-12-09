/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Generation
 * File: PreflightCleanup.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Storage;
using Microsoft.Extensions.Logging;

using SlideGenerator.Domain.Generation.Requests;

namespace SlideGenerator.Application.Generation.Jobs;

/// <summary>
///     Runs first when a fresh (non-resumed) job starts, to delete that job's own working (partial) file left by
///     an earlier, unfinished run of the same job. Never touches the job's final output — that must survive until
///     the new result is complete — and never its parent directory or sibling files, since other jobs may share
///     the same output folder.
/// </summary>
internal static class PreflightCleanup
{
    /// <summary>Deletes <paramref name="outputPath" /> if it exists and ensures its parent directory exists.</summary>
    internal static void Run(IFileStore files, string outputPath, ILogger logger)
    {
        try
        {
            var dir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir)) files.CreateDirectory(dir);
            if (!files.FileExists(outputPath)) return;

            files.DeleteFile(outputPath);
            logger.LogInformation("Removed prior working file '{OutputPath}'", outputPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Failed to clean up prior output at '{OutputPath}'", outputPath);
        }
    }
}