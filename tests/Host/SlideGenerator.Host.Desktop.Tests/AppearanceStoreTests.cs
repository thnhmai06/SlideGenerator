/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Host.Desktop.Tests
 * File: AppearanceStoreTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SlideGenerator.Host.Desktop.Services.Appearance;
using Xunit;

namespace SlideGenerator.Host.Desktop.Tests;

/// <summary>
///     Tests for <see cref="AppearanceStore" />: what it saves is what a new store loads, and an unreadable
///     file never stops the application from starting.
/// </summary>
public sealed class AppearanceStoreTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"appearance-{Guid.NewGuid():N}.json");

    /// <summary>Removes the temporary file.</summary>
    public void Dispose()
    {
        if (File.Exists(_path)) File.Delete(_path);
    }

    private AppearanceStore Create() => new(NullLogger<AppearanceStore>.Instance, _path);

    /// <summary>Update then Load on a fresh store returns the same appearance.</summary>
    [Fact]
    public async Task Update_ThenLoadOnNewStore_RoundTrips()
    {
        var saved = new AppearanceSetting { Theme = ThemeMode.Dark, Language = "vi", ReducedMotion = true };
        await Create().Update(saved);

        var loaded = Create();
        await loaded.Load();

        loaded.Current.Should().Be(saved);
    }

    /// <summary>A corrupt file falls back to the defaults.</summary>
    [Fact]
    public async Task Load_CorruptFile_KeepsDefaults()
    {
        await File.WriteAllTextAsync(_path, "{ not json");

        var store = Create();
        await store.Load();

        store.Current.Should().Be(new AppearanceSetting());
    }

    /// <summary>A missing file keeps the defaults.</summary>
    [Fact]
    public async Task Load_MissingFile_KeepsDefaults()
    {
        var store = Create();
        await store.Load();

        store.Current.Should().Be(new AppearanceSetting());
    }
}
