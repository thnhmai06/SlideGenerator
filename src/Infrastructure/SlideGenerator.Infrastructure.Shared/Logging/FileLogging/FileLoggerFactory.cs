/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Shared
 * File: FileLoggerFactory.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Extensions.Logging;

using SlideGenerator.Application.Logging;
using SlideGenerator.Infrastructure.Shared.Logging;
using SlideGenerator.Infrastructure.Shared.Logging.Formats;

namespace SlideGenerator.Infrastructure.Shared.Logging.FileLogging;

/// <summary>
///     Creates file-backed <see cref="ILoggerFactory" /> instances using the Serilog infrastructure.
///     Each factory owns a dedicated Serilog file sink; callers obtain named
///     <see cref="Microsoft.Extensions.Logging.ILogger" />
///     instances via <see cref="ILoggerFactory.CreateLogger" />.
///     Every <see cref="CreateFile" /> call builds its logger from a fresh <see cref="LoggerConfiguration" /> supplied by the configuration factory, so one instance can serve any number of log files.
/// </summary>
internal sealed class SerilogFileLoggerFactory(Func<LoggerConfiguration> createConfiguration) : IFileLoggerFactory
{
    /// <inheritdoc />
    public ILoggerFactory CreateFile(
        string filePath, IReadOnlyList<string>? scopePropertyNames = null, Action<LogNotification>? onLogEvent = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        var directory = Path.GetDirectoryName(Path.GetFullPath(filePath));
        if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);

        var scope = scopePropertyNames ?? [];
        // A LoggerConfiguration builds one logger only and every WriteTo adds a sink to it, so each file needs a fresh one.
        var loggerConfig = createConfiguration().WriteTo.File(new FileLogFormatter(scope), filePath);
        if (onLogEvent != null)
            loggerConfig = loggerConfig.WriteTo.Sink(new ScopeNotifyingSink(scope, onLogEvent));

        return new SerilogLoggerFactory(loggerConfig.CreateLogger(), true);
    }
}