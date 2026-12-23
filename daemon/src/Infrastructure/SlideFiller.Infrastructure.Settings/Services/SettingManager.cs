/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Settings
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
using SlideFiller.Application.Settings.Ports;
using SlideFiller.Domain.Settings;
using SlideFiller.Infrastructure.Storage.Services;
using SlideFiller.Shared;

namespace SlideFiller.Infrastructure.Settings.Services;

/// <summary>
///     Manages the loading, saving, and state of the application's <see cref="Setting" /> configuration.
///     Persists to <c>UserSettings.json</c> (in the same folder as <see cref="NameAndPaths.DataFolder.DataFile" />)
///     under the <c>"Application"</c> section.
/// </summary>
/// <param name="logger">The logger instance.</param>
/// <param name="filePath">
///     Overrides the settings file path; used only by tests to avoid touching the real user settings
///     file. When <see langword="null" />, the real settings path is used.
/// </param>
internal sealed class SettingManager(ILogger<SettingManager>? logger = null, string? filePath = null)
	: ISettingManager
{
	private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
	private readonly SemaphoreSlim _gate = new(1, 1);

	/// <summary>
	///     Gets the full file path where settings are stored.
	/// </summary>
	private string FilePath => filePath ?? NameAndPaths.DataFolder.SettingsFile.GetFilePath(".json");

	/// <inheritdoc />
	public Setting Current { get; private set; } = new();

	/// <summary>
	///     Asynchronously loads settings from the disk. If the file does not exist, creates it with
	///     default settings.
	/// </summary>
	/// <returns>True if an existing settings file was loaded; false if a new default file was created.</returns>
	public async Task<bool> Load()
	{
		if (!File.Exists(FilePath))
		{
			logger?.LogWarning("Setting file not found at {Path}. Creating with default settings.", L(FilePath));
			await StoreDefaults().ConfigureAwait(false);
			return false;
		}

		try
		{
			logger?.LogDebug("Loading settings from {Path}", L(FilePath));
			var source = await File.ReadAllTextAsync(FilePath).ConfigureAwait(false);
			var root = JsonSerializer.Deserialize<AppSettingsRoot>(source, JsonOptions);
			Current = root?.Application ?? new Setting();
			logger?.LogInformation("Successfully loaded settings from {Path}", L(FilePath));
		}
		catch (Exception e)
		{
			logger?.LogError(e, "Error loading settings from {Path}. Resetting to defaults.", L(FilePath));
			await StoreDefaults().ConfigureAwait(false);
			return false;
		}

		return true;
	}

	/// <inheritdoc />
	public async Task Save()
	{
		await _gate.WaitAsync().ConfigureAwait(false);
		try
		{
			await Write(Current).ConfigureAwait(false);
		}
		finally
		{
			_gate.Release();
		}
	}

	/// <inheritdoc />
	public async Task<Result<Setting>> Update(SettingPatch patch, Action<Setting>? stored = null)
	{
		await _gate.WaitAsync().ConfigureAwait(false);
		try
		{
			var result = Current.Apply(patch);
			if (result.Value is not { } setting || setting == Current) return result;

			await Write(setting).ConfigureAwait(false);
			Current = setting;
			stored?.Invoke(setting);
			return result;
		}
		finally
		{
			_gate.Release();
		}
	}

	private async Task StoreDefaults()
	{
		Current = new Setting();
		await Save().ConfigureAwait(false);
	}

	/// <summary>Replaces the file in one step, so a crash leaves either the old content or the new one.</summary>
	private async Task Write(Setting setting)
	{
		try
		{
			logger?.LogDebug("Saving settings to {Path}", L(FilePath));
			var folderName = Path.GetDirectoryName(FilePath);
			if (!string.IsNullOrEmpty(folderName)) Directory.CreateDirectory(folderName);

			var temp = FilePath + ".tmp";
			await using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
			{
				await JsonSerializer.SerializeAsync(stream, new AppSettingsRoot(setting), JsonOptions)
					.ConfigureAwait(false);
				stream.Flush(true);
			}

			File.Move(temp, FilePath, true);
			logger?.LogInformation("Successfully saved settings to {Path}", L(FilePath));
		}
		catch (Exception e)
		{
			logger?.LogError(e, "Error saving settings to {Path}", L(FilePath));
			throw;
		}
	}

	private static string L(string? s)
	{
		return s?.ReplaceLineEndings(" ") ?? "";
	}

	/// <summary>The settings file's root shape: settings live under the <c>"Application"</c> key.</summary>
	private sealed record AppSettingsRoot(Setting Application);
}