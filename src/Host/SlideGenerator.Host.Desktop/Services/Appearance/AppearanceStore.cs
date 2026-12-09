/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Host.Desktop
 * File: AppearanceStore.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.Json;
using Microsoft.Extensions.Logging;
using SlideGenerator.Infrastructure.Shared.Paths;

namespace SlideGenerator.Host.Desktop.Services.Appearance;

/// <summary>
///     Discriminates which theme variant the application should render.
/// </summary>
public enum ThemeMode
{
    /// <summary>Follow the operating system's theme preference.</summary>
    System,

    /// <summary>Always render the light variant.</summary>
    Light,

    /// <summary>Always render the dark variant.</summary>
    Dark
}

/// <summary>
///     How the desktop looks: theme, language and motion. A presentation concern of this host, not business.
/// </summary>
public sealed record AppearanceSetting
{
    /// <summary>Gets the theme variant to apply.</summary>
    public ThemeMode Theme { get; init; } = ThemeMode.System;

    /// <summary>
    ///     Gets the UI culture name (e.g. <c>"vi"</c>, <c>"en"</c>), or empty to follow
    ///     <see cref="System.Globalization.CultureInfo.CurrentUICulture" />.
    /// </summary>
    public string Language { get; init; } = string.Empty;

    /// <summary>Gets whether animations should be skipped in favor of instant state changes.</summary>
    public bool ReducedMotion { get; init; }
}

/// <summary>
///     Keeps the current <see cref="AppearanceSetting" /> and persists it to the desktop's own file.
/// </summary>
public interface IAppearanceStore
{
    /// <summary>Gets the current appearance.</summary>
    AppearanceSetting Current { get; }

    /// <summary>Reads the appearance from disk; keeps the defaults when the file is missing or unreadable.</summary>
    Task Load();

    /// <summary>Replaces the current appearance and persists it.</summary>
    Task Update(AppearanceSetting appearance);
}

/// <inheritdoc />
public sealed class AppearanceStore(ILogger<AppearanceStore> logger, string? filePath = null) : IAppearanceStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private string FilePath => filePath ?? Path.Combine(NameAndPaths.DataFolder.FolderPath, "Appearance.json");

    /// <inheritdoc />
    public AppearanceSetting Current { get; private set; } = new();

    /// <inheritdoc />
    public async Task Load()
    {
        var path = Path.GetFullPath(FilePath);
        if (!File.Exists(path)) return;
        try
        {
            var text = await File.ReadAllTextAsync(path).ConfigureAwait(false);
            Current = JsonSerializer.Deserialize<AppearanceSetting>(text, JsonOptions) ?? new AppearanceSetting();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Appearance file unreadable; using defaults.");
        }
    }

    /// <inheritdoc />
    public async Task Update(AppearanceSetting appearance)
    {
        Current = appearance;
        var path = Path.GetFullPath(FilePath);
        try
        {
            await File.WriteAllTextAsync(path, JsonSerializer.Serialize(appearance, JsonOptions)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Appearance file not saved.");
        }
    }
}
