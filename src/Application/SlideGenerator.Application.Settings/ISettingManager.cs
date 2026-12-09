/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Settings
 * File: SettingManager.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.Json;
using Microsoft.Extensions.Logging;

using SlideGenerator.Domain.Settings;
namespace SlideGenerator.Application.Settings;

/// <summary>
///     Provides read-only access to the current application configuration.
/// </summary>
public interface ISettingProvider
{
    /// <summary>
    ///     Gets the current active <see cref="Setting" /> configuration.
    /// </summary>
    public Setting Current { get; }
}

/// <summary>
///     Defines the contract for managing the application settings lifecycle:
///     load from disk, persist to disk, update in memory, and reset to defaults.
/// </summary>
public interface ISettingManager : ISettingProvider
{
    /// <summary>Loads settings from the persisted YAML file into memory.</summary>
    /// <returns><see langword="true" /> if the file existed and was loaded; <see langword="false" /> if defaults were used.</returns>
    Task<bool> Load();

    /// <summary>Persists the current in-memory settings to disk.</summary>
    Task Save();

    /// <summary>Resets all settings to factory defaults and persists them to disk.</summary>
    Task ResetToDefaults();

    /// <summary>
    ///     Replaces the current settings with <paramref name="newSetting" /> and persists them to disk.
    /// </summary>
    Task Update(Setting newSetting);
}
