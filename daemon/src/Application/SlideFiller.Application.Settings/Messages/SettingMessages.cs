/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Settings
 * File: SettingMessages.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Domain.Settings;
using SlideFiller.Shared;

namespace SlideFiller.Application.Settings.Messages;

/// <summary>Gets the current settings.</summary>
public sealed record GetSettings : IRequest<Setting>;

/// <summary>Changes some of the settings and saves them.</summary>
/// <param name="Patch">The fields to change.</param>
public sealed record UpdateSettings(SettingPatch Patch) : IRequest<Result<Setting>>;

/// <summary>Gets the factory settings.</summary>
public sealed record GetDefaultSettings : IRequest<Setting>;

/// <summary>The settings changed.</summary>
/// <param name="Setting">The settings now in effect.</param>
public sealed record SettingsChanged(Setting Setting) : Event;