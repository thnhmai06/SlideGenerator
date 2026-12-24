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
///     Persists to <c>UserSettings.json</c> (see <see cref="NameAndPaths.SettingsFolder" />)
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

	// The stored file could not be read: it is not written over before it has been.
	private bool _unread;

	/// <summary>
	///     Gets the full file path where settings are stored.
	/// </summary>
	private string FilePath => filePath ?? NameAndPaths.SettingsFolder.FilePath;

	/// <inheritdoc />
	public Setting Current { get; private set; } = new();

	/// <summary>
	///     Asynchronously loads settings from the disk. If the file does not exist, creates it with
	///     default settings. A file that cannot be read is left alone and the defaults are used; one that is not valid
	///     is first kept as <c>*.broken.json</c>.
	/// </summary>
	/// <returns>True if an existing settings file was loaded; false if the defaults are in use.</returns>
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
			Current = await Read().ConfigureAwait(false);
			logger?.LogInformation("Successfully loaded settings from {Path}", L(FilePath));
			return true;
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
			logger?.LogError(e, "Cannot read the settings at {Path}. Using the defaults.", L(FilePath));
			Current = new Setting();
			_unread = true;
		}
		catch (Exception e)
		{
			var broken = Path.ChangeExtension(FilePath, ".broken.json");
			logger?.LogError(e, "Invalid settings at {Path}. Keeping them as {Broken} and using the defaults.",
				L(FilePath), L(broken));
			Current = new Setting();
			try
			{
				File.Move(FilePath, broken, true);
				await StoreDefaults().ConfigureAwait(false);
			}
			catch (Exception moving) when (moving is IOException or UnauthorizedAccessException)
			{
				logger?.LogError(moving, "Cannot set the settings at {Path} aside.", L(FilePath));
				_unread = true;
			}
		}

		return false;
	}

	/// <inheritdoc />
	public async Task Save()
	{
		await _gate.WaitAsync().ConfigureAwait(false);
		try
		{
			await ReadUnread().ConfigureAwait(false);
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
			var reread = await ReadUnread().ConfigureAwait(false);
			var result = Current.Apply(patch);
			if (result.Value is not { } setting || (setting == Current && !reread)) return result;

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

	// A start goes on without its settings file; Write has logged why it could not be made.
	private async Task StoreDefaults()
	{
		Current = new Setting();
		try
		{
			await Save().ConfigureAwait(false);
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
		}
	}

	private async Task<Setting> Read()
	{
		var source = await File.ReadAllTextAsync(FilePath).ConfigureAwait(false);
		return JsonSerializer.Deserialize<AppSettingsRoot>(source, JsonOptions)?.Application ?? new Setting();
	}

	/// <summary>Takes up the file that could not be read before; it throws while the file still cannot be.</summary>
	private async Task<bool> ReadUnread()
	{
		if (!_unread) return false;
		if (File.Exists(FilePath)) Current = await Read().ConfigureAwait(false);
		_unread = false;
		return true;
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