/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Storage
 * File: NameAndPaths.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Data.Sqlite;

namespace SlideFiller.Infrastructure.Storage.Services;

/// <summary>
///     Defines naming conventions and constant values related to application settings.
/// </summary>
public static class NameAndPaths
{
	/// <summary>Environment variable that moves <c>UserPath</c> elsewhere (the tests use a temporary folder).</summary>
	public const string UserPathVariable = "SLIDEFILLER_USER_PATH";

	/// <summary>
	///     Gets the base path for application-local data (executable directory).
	/// </summary>
	public static string BasePath => Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory);

	/// <summary>
	///     Gets the SlideFiller folder of the user, which holds everything the application stores.
	/// </summary>
	public static string UserPath =>
		Environment.GetEnvironmentVariable(UserPathVariable) is { Length: > 0 } overridden
			? Path.GetFullPath(overridden)
			: Path.GetFullPath(Path.Combine(
				Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), // %LOCALAPPDATA%
				Application.Name));

	/// <summary>
	///     Ensures that all required application directories exist on the disk, and drops the slide previews of the
	///     last run.
	/// </summary>
	public static void InitializeDirectories()
	{
		Directory.CreateDirectory(UserPath);
		Directory.CreateDirectory(SettingsFolder.FolderPath);
		Directory.CreateDirectory(LogsFolder.SystemPath);
		Directory.CreateDirectory(LogsFolder.RunsPath);
		Directory.CreateDirectory(RunsFolder.CachePath);
		Directory.CreateDirectory(RunsFolder.WorkingPath);
		PreviewsFolder.Clear();
		Directory.CreateDirectory(PreviewsFolder.FolderPath);
	}

	/// <summary>
	///     Provides metadata and identification constants for the application.
	/// </summary>
	public static class Application
	{
		/// <summary>The official application name.</summary>
		public const string Name = "SlideFiller";
	}

	/// <summary>
	///     Provides naming conventions for application instance locking mechanisms.
	/// </summary>
	public static class AppLocker
	{
		/// <summary>
		///     Gets the lock file of the daemon that listens on <paramref name="pipeName" />. It sits under the
		///     user's local application data whatever <c>UserPath</c> is, so its scope equals the pipe's: the same
		///     name from any session or <c>SLIDEFILLER_USER_PATH</c> meets the same lock.
		/// </summary>
		/// <param name="pipeName">
		///     The pipe name; it becomes a file name, so it must hold only letters, digits, <c>_</c> and
		///     <c>-</c>.
		/// </param>
		public static string LockPath(string pipeName)
		{
			return Path.GetFullPath(Path.Combine(
				Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
				Application.Name, $"{pipeName}.lock"));
		}
	}

	/// <summary>
	///     Provides predefined folder paths for the logs of the daemon and of its runs.
	/// </summary>
	public static class LogsFolder
	{
		/// <summary>Gets the folder of the daemon's own logs.</summary>
		public static string SystemPath => Path.Combine(UserPath, "Logs", "System");

		/// <summary>Gets the folder of the logs of the runs.</summary>
		public static string RunsPath => Path.Combine(UserPath, "Logs", "Runs");
	}

	/// <summary>
	///     Provides what belongs to the runs: the database, and the folders each run keeps while it lasts.
	/// </summary>
	public static class RunsFolder
	{
		/// <summary>Gets the folder of the runs.</summary>
		public static string FolderPath => Path.Combine(UserPath, "Runs");

		/// <summary>Gets the shared SQLite database.</summary>
		public static string DatabasePath => Path.Combine(FolderPath, "Data.db");

		/// <summary>Gets the SQLite connection string for the shared database.</summary>
		public static string ConnectionString =>
			new SqliteConnectionStringBuilder { DataSource = DatabasePath }.ConnectionString;

		/// <summary>Gets the folder holding one sub-directory of downloads per run.</summary>
		public static string CachePath => Path.Combine(FolderPath, "Cache");

		/// <summary>Gets the folder holding one sub-directory of work in progress per run.</summary>
		public static string WorkingPath => Path.Combine(FolderPath, "Working");
	}

	/// <summary>
	///     Provides the folder of the rendered slide previews, one sub-directory per presentation version.
	/// </summary>
	public static class PreviewsFolder
	{
		/// <summary>Gets the folder of the previews.</summary>
		public static string FolderPath => Path.Combine(UserPath, "Previews");

		/// <summary>
		///     Deletes every stored preview, best-effort: a preview that cannot be removed is rendered again later.
		/// </summary>
		public static void Clear()
		{
			try
			{
				if (Directory.Exists(FolderPath)) Directory.Delete(FolderPath, true);
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
				_ = ex;
			}
		}
	}

	/// <summary>
	///     Provides the path of the settings file.
	/// </summary>
	public static class SettingsFolder
	{
		/// <summary>Gets the folder of the settings.</summary>
		public static string FolderPath => Path.Combine(UserPath, "Settings");

		/// <summary>Gets the settings file.</summary>
		public static string FilePath => Path.Combine(FolderPath, "UserSettings.json");
	}
}
