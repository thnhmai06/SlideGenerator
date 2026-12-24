/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Settings
 * File: ISettingManager.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Settings;
using SlideFiller.Shared;

namespace SlideFiller.Application.Settings.Ports;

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
///     load from disk, persist to disk and change.
/// </summary>
public interface ISettingManager : ISettingProvider
{
	/// <summary>Loads settings from the persisted YAML file into memory.</summary>
	/// <returns><see langword="true" /> if the file existed and was loaded; <see langword="false" /> if defaults were used.</returns>
	Task<bool> Load();

	/// <summary>Persists the current in-memory settings to disk.</summary>
	Task Save();

	/// <summary>Changes some of the settings and persists them to disk. Callers may run at the same time.</summary>
	/// <param name="patch">The fields to change.</param>
	/// <param name="stored">
	///     Receives the new settings when something was stored, one call at a time and in the order of the changes. It must
	///     not block or change the settings.
	/// </param>
	/// <returns>The settings now in effect, or the problem with the change.</returns>
	/// <exception cref="IOException">The settings could not be saved; they are as before.</exception>
	Task<Result<Setting>> Update(SettingPatch patch, Action<Setting>? stored = null);
}
