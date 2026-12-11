/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Settings
 * File: SettingMessages.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideGenerator.Application.Workflows.Messages;
using SlideGenerator.Domain.Settings;

namespace SlideGenerator.Application.Settings.Messages;

/// <summary>Gets the current settings.</summary>
public sealed record GetSettings : IRequest<Setting>;

/// <summary>Replaces the settings and saves them.</summary>
/// <param name="Setting">The new settings.</param>
public sealed record UpdateSettings(Setting Setting) : IRequest;

/// <summary>Restores the factory settings and saves them.</summary>
public sealed record ResetSettings : IRequest<Setting>;

/// <summary>The settings changed.</summary>
/// <param name="Setting">The settings now in effect.</param>
public sealed record SettingsChanged(Setting Setting) : Event;
