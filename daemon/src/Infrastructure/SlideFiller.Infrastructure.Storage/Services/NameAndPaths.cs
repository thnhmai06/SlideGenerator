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
	/// <summary>
	///     Gets whether the application was built in portable mode (<c>-p:Portable=true</c> at build time).
	///     When <see langword="true" />, all user data is stored relative to the executable directory.
	/// </summary>
	public const bool Portable =
#if PORTABLE
        true;
#else
		false;
#endif
	/// <summary>Environment variable that moves <c>UserPath</c> elsewhere (the tests use a temporary folder).</summary>
	public const string UserPathVariable = "SLIDEFILLER_USER_PATH";

	/// <summary>
	///     Gets the base path for application-local data (executable directory).
	/// </summary>
	public static string BasePath => Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory);

	/// <summary>
	///     Gets the base path for user-specific application data.
	///     Returns <see cref="BasePath" /> when running in portable mode.
	/// </summary>
	private static string UserPath =>
		Environment.GetEnvironmentVariable(UserPathVariable) is { Length: > 0 } overridden
			? Path.GetFullPath(overridden)
			: Portable
				? BasePath
				: Path.GetFullPath(Path.Combine(
					Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), // %LOCALAPPDATA%
					Application.Name));

	/// <summary>
	///     Ensures that all required application directories (data, logs, assets) exist on the disk.
	/// </summary>
	public static void InitializeDirectories()
	{
		Directory.CreateDirectory(UserPath);

		// Logs
		Directory.CreateDirectory(LogsFolder.SystemPath);
		Directory.CreateDirectory(LogsFolder.WorkflowPath);

		// Temp: per-workflow download caches, and slide previews (rebuilt on demand, so cleared at every start)
		Directory.CreateDirectory(TempFolder.WorkflowsPath);
		TempFolder.ClearPreviews();
		Directory.CreateDirectory(TempFolder.PreviewsPath);

		// Data
		Directory.CreateDirectory(DataFolder.FolderPath);

		// Imported recipe resources
		Directory.CreateDirectory(ImportedFolder.WorkbooksPath);
		Directory.CreateDirectory(ImportedFolder.PresentationsPath);
		Directory.CreateDirectory(ImportedFolder.ImagesPath);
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
		///     Gets the path to the single-instance PID lock file.
		/// </summary>
		public static string PidPath => Path.Combine(UserPath, "Instance.pid");

		/// <summary>
		///     Gets the lock file of the daemon that listens on <paramref name="pipeName" />. It sits under the
		///     user's local application data whatever <c>UserPath</c> is, so its scope equals the pipe's: the same
		///     name from any session, portable build or <c>SLIDEFILLER_USER_PATH</c> meets the same lock.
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
	///     Provides predefined folder paths for storing system and workflow logs.
	/// </summary>
	public static class LogsFolder
	{
		/// <summary>
		///     Represents the path to the folder designated for storing system logs.
		/// </summary>
		public static string SystemPath => Path.Combine(UserPath, "Logs", "System");

		/// <summary>
		///     Represents the predefined folder path for storing workflow logs.
		/// </summary>
		public static string WorkflowPath => Path.Combine(UserPath, "Logs", "Workflows");
	}

	/// <summary>
	///     Provides the app-wide cache directories: the per-workflow download caches and the slide previews.
	///     They live under the user's own data folder, not the shared OS temp folder, so other users of the
	///     machine can neither read them nor plant files in them.
	/// </summary>
	public static class TempFolder
	{
		/// <summary>
		///     Gets the root directory of everything the application caches, inside <see cref="UserPath" />.
		/// </summary>
		public static string RootPath => Path.Combine(UserPath, "Cache");

		/// <summary>
		///     Gets the directory holding one sub-directory of cached downloads per workflow.
		/// </summary>
		public static string WorkflowsPath => Path.Combine(RootPath, "Workflows");

		/// <summary>
		///     Gets the directory holding the rendered slide previews, one sub-directory per presentation version.
		/// </summary>
		public static string PreviewsPath => Path.Combine(RootPath, "Previews");

		/// <summary>
		///     Deletes every stored preview, best-effort: a preview that cannot be removed is rendered again later.
		/// </summary>
		public static void ClearPreviews()
		{
			try
			{
				if (Directory.Exists(PreviewsPath)) Directory.Delete(PreviewsPath, true);
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
				_ = ex;
			}
		}
	}

	/// <summary>
	///     Provides the destination folders <c>IRecipePackageService.ImportAsync</c> extracts a <c>.recipe</c>
	///     package's workbook/presentation resources into.
	/// </summary>
	public static class ImportedFolder
	{
		/// <summary>Gets the folder imported workbook files are extracted into.</summary>
		public static string WorkbooksPath => Path.Combine(UserPath, "Imported", "Workbooks");

		/// <summary>Gets the folder imported presentation files are extracted into.</summary>
		public static string PresentationsPath => Path.Combine(UserPath, "Imported", "Presentations");

		/// <summary>Gets the folder imported fallback image files are extracted into.</summary>
		public static string ImagesPath => Path.Combine(UserPath, "Imported", "Images");
	}

	/// <summary>
	///     Provides predefined folder paths and connection settings for application data storage.
	/// </summary>
	public static class DataFolder
	{
		/// <summary>
		///     Gets the root directory path for application data files.
		/// </summary>
		public static string FolderPath => Path.Combine(UserPath, "Data");

		/// <summary>
		///     Contains naming rules for the single shared SQLite database (<c>Recipes</c>/<c>Workflows</c>/
		///     <c>Jobs</c> tables) — replaces the old per-purpose <c>Workflows.db</c>/<c>Recipes.db</c>/
		///     <c>Cache.db</c>/<c>Studio.db</c> split.
		/// </summary>
		public static class DataFile
		{
			private const string FileName = "Data";

			/// <summary>
			///     Gets the SQLite connection string for the shared database.
			/// </summary>
			public static string ConnectionString =>
				new SqliteConnectionStringBuilder { DataSource = FilePath }.ConnectionString;

			/// <summary>
			///     Gets the full path to the shared SQLite database.
			/// </summary>
			public static string FilePath => Path.Combine(FolderPath, $"{FileName}.db");
		}

		/// <summary>
		///     Contains naming rules for the general application settings file.
		/// </summary>
		public static class SettingsFile
		{
			/// <summary>
			///     The default base filename for the settings file.
			/// </summary>
			private const string FileName = "UserSettings";

			/// <summary>
			///     Calculates the full file path for the settings file with the specified extension.
			/// </summary>
			/// <param name="ext">The file extension to append.</param>
			/// <returns>The complete path to the settings file.</returns>
			public static string GetFilePath(string ext)
			{
				return Path.Combine(FolderPath, $"{FileName}{ext}");
			}
		}
	}
}