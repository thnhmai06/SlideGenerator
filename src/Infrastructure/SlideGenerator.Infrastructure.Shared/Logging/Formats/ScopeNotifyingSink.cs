/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Shared
 * File: ScopeNotifyingSink.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Globalization;
using Serilog.Core;
using Serilog.Events;

using SlideGenerator.Infrastructure.Shared.Logging;

using Microsoft.Extensions.Logging;
using SlideGenerator.Application.Logging;
namespace SlideGenerator.Infrastructure.Shared.Logging.Formats;

/// <summary>
///     Serilog sink that forwards every log event to a callback as a <see cref="LogNotification" />,
///     carrying the scope path built from whichever of <paramref name="scopePropertyNames" /> are present.
///     Runs alongside the file sink — never the only sink, since it does not itself persist anything.
/// </summary>
/// <param name="scopePropertyNames">Ordered property names to join into <see cref="LogNotification.Location" />.</param>
/// <param name="onLogEvent">Callback invoked for every emitted event.</param>
internal sealed class ScopeNotifyingSink(
    IReadOnlyCollection<string> scopePropertyNames,
    Action<LogNotification> onLogEvent)
    : ILogEventSink
{
    /// <inheritdoc />
    public void Emit(LogEvent logEvent)
    {
        onLogEvent(new LogNotification
        {
            Timestamp = logEvent.Timestamp,
            Location = logEvent.BuildScopePath(scopePropertyNames),
            Level = ToLogLevel(logEvent.Level),
            Message = logEvent.RenderMessage(CultureInfo.InvariantCulture)
        });
    }

    private static LogLevel ToLogLevel(LogEventLevel level)
    {
        return level switch
        {
            LogEventLevel.Verbose => LogLevel.Trace,
            LogEventLevel.Debug => LogLevel.Debug,
            LogEventLevel.Information => LogLevel.Information,
            LogEventLevel.Warning => LogLevel.Warning,
            LogEventLevel.Error => LogLevel.Error,
            _ => LogLevel.Critical
        };
    }
}
